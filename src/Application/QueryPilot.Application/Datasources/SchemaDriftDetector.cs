using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using QueryPilot.Domain.Messaging;
using QueryPilot.Domain.SavedQueries;
using QueryPilot.Infrastructure.Persistence;

namespace QueryPilot.Application.Datasources;

/// <summary>
/// Detects schema drift by comparing the most recent two
/// <c>schema_metadata</c> snapshots. Affected saved queries are flagged
/// and an event is emitted so the UI can prompt for review (REQ-NL2SQL-FR-011).
/// </summary>
public interface ISchemaDriftDetector
{
  Task<SchemaDriftReport?> DetectAsync(
    Guid tenantId,
    Guid datasourceId,
    CancellationToken ct = default);
}

public sealed record SchemaDriftReport(
  Guid DatasourceId,
  string PreviousHash,
  string CurrentHash,
  IReadOnlyList<string> AddedTables,
  IReadOnlyList<string> RemovedTables,
  IReadOnlyList<SchemaColumnChange> ModifiedColumns,
  IReadOnlyList<SavedQueryDrift> AffectedSavedQueries);

public sealed record SchemaColumnChange(string Table, string Column, string Change);

public sealed record SavedQueryDrift(Guid SavedQueryId, string Name, IReadOnlyList<string> References);

public sealed class SchemaDriftDetector(QueryPilotDbContext db) : ISchemaDriftDetector
{
  public async Task<SchemaDriftReport?> DetectAsync(
    Guid tenantId,
    Guid datasourceId,
    CancellationToken ct = default)
  {
    var snapshots = await db.SchemaMetadata
      .AsNoTracking()
      .Where(m => m.DatasourceId == datasourceId)
      .OrderByDescending(m => m.IngestedAt)
      .Take(2)
      .ToListAsync(ct)
      .ConfigureAwait(false);
    if (snapshots.Count < 2) return null;

    var current = snapshots[0];
    var previous = snapshots[1];
    if (current.ContentHash == previous.ContentHash) return null;

    var addedTables = DiffTables(previous, current, isAdded: true);
    var removedTables = DiffTables(previous, current, isAdded: false);
    var modifiedColumns = DiffColumns(previous, current);

    var savedQueries = await db.SavedQueries
      .Where(s => s.TenantId == tenantId && s.DatasourceId == datasourceId)
      .Include(s => s.Revisions)
      .ToListAsync(ct)
      .ConfigureAwait(false);

    var affected = new List<SavedQueryDrift>();
    foreach (var sq in savedQueries)
    {
      var refs = FindReferences(sq, removedTables, modifiedColumns);
      if (refs.Count > 0)
      {
        affected.Add(new SavedQueryDrift(sq.Id, sq.Name, refs));
      }
    }

    if (affected.Count > 0)
    {
      var payload = JsonSerializer.SerializeToDocument(new
      {
        datasource_id = datasourceId,
        previous_hash = previous.ContentHash,
        current_hash = current.ContentHash,
        added_tables = addedTables,
        removed_tables = removedTables,
        modified_columns = modifiedColumns.Select(c => new { table = c.Table, column = c.Column, change = c.Change }),
      });
      db.OutboxEvents.Add(OutboxEvent.Create(datasourceId, "querypilot.v1.datasource.schema_drift_detected", payload));
      await db.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    return new SchemaDriftReport(
      datasourceId, previous.ContentHash, current.ContentHash,
      addedTables, removedTables, modifiedColumns, affected);
  }

  private static IReadOnlyList<string> DiffTables(SchemaMetadata prev, SchemaMetadata curr, bool isAdded)
  {
    var p = ExtractTableNames(prev);
    var c = ExtractTableNames(curr);
    return isAdded ? c.Except(p).ToList() : p.Except(c).ToList();
  }

  private static IReadOnlyList<SchemaColumnChange> DiffColumns(SchemaMetadata prev, SchemaMetadata curr)
  {
    var p = ExtractColumns(prev);
    var c = ExtractColumns(curr);
    var changes = new List<SchemaColumnChange>();
    foreach (var (key, pType) in p)
    {
      if (c.TryGetValue(key, out var cType))
      {
        if (cType != pType)
        {
          changes.Add(new SchemaColumnChange(
            Table: key.Split('.')[0],
            Column: key.Split('.')[1],
            Change: $"type:{pType}->{cType}"));
        }
      }
      else
      {
        changes.Add(new SchemaColumnChange(
          Table: key.Split('.')[0],
          Column: key.Split('.')[1],
          Change: "removed"));
      }
    }
    return changes;
  }

  private static HashSet<string> ExtractTableNames(SchemaMetadata m)
  {
    var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    if (m.RawManifest.RootElement.ValueKind != JsonValueKind.Array) return result;
    foreach (var el in m.RawManifest.RootElement.EnumerateArray())
    {
      if (el.TryGetProperty("table", out var t)) result.Add(t.GetString() ?? string.Empty);
    }
    return result;
  }

  private static Dictionary<string, string> ExtractColumns(SchemaMetadata m)
  {
    var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    if (m.RawManifest.RootElement.ValueKind != JsonValueKind.Array) return result;
    foreach (var el in m.RawManifest.RootElement.EnumerateArray())
    {
      var t = el.TryGetProperty("table", out var tProp) ? tProp.GetString() ?? string.Empty : string.Empty;
      var c = el.TryGetProperty("column", out var cProp) ? cProp.GetString() ?? string.Empty : string.Empty;
      var dt = el.TryGetProperty("data_type", out var dProp) ? dProp.GetString() ?? string.Empty : string.Empty;
      if (!string.IsNullOrEmpty(t) && !string.IsNullOrEmpty(c))
      {
        result[$"{t}.{c}"] = dt;
      }
    }
    return result;
  }

  private static IReadOnlyList<string> FindReferences(
    SavedQuery sq, IReadOnlyList<string> removed, IReadOnlyList<SchemaColumnChange> modified)
  {
    var refs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    foreach (var rev in sq.Revisions.Where(r => r.Id == sq.CurrentRevisionId))
    {
      foreach (var removedTable in removed)
      {
        if (rev.SqlText.Contains(removedTable, StringComparison.OrdinalIgnoreCase))
        {
          refs.Add(removedTable);
        }
      }
      foreach (var change in modified)
      {
        var qualified = $"{change.Table}.{change.Column}";
        if (rev.SqlText.Contains(qualified, StringComparison.OrdinalIgnoreCase))
        {
          refs.Add(qualified);
        }
      }
    }
    return refs.ToList();
  }
}
