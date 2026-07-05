using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using QueryPilot.Application.AuditLog;
using QueryPilot.Domain.AuditLog;
using QueryPilot.Domain.Messaging;
using QueryPilot.Domain.SavedQueries;
using QueryPilot.Infrastructure.Persistence;

namespace QueryPilot.Application.SavedQueries;

public interface ISavedQueryService
{
  Task<SavedQuery> PublishAsync(
    Guid tenantId,
    Guid ownerUserId,
    string name,
    string? description,
    Guid datasourceId,
    string sqlText,
    IReadOnlyList<QueryParameter> parameters,
    IReadOnlyList<string>? tags,
    Guid correlationId,
    CancellationToken ct = default);

  Task<SavedQueryRevision> AddRevisionAsync(
    Guid tenantId,
    Guid userId,
    Guid savedQueryId,
    string sqlText,
    IReadOnlyList<QueryParameter> parameters,
    string? changeNote,
    Guid correlationId,
    CancellationToken ct = default);

  Task<IReadOnlyList<SavedQuerySummary>> ListAsync(
    Guid tenantId,
    Guid? datasourceId,
    string? tag,
    string? q,
    int limit,
    CancellationToken ct = default);

  Task<SavedQueryDetail?> GetAsync(
    Guid tenantId,
    Guid savedQueryId,
    CancellationToken ct = default);
}

public sealed record QueryParameter(string Name, string Type, bool Required, object? Default);

public sealed record SavedQuerySummary(
  Guid Id,
  string Name,
  string? Description,
  Guid DatasourceId,
  Guid OwnerUserId,
  DateTimeOffset CreatedAt,
  DateTimeOffset UpdatedAt,
  IReadOnlyList<string> Tags);

public sealed record SavedQueryDetail(
  Guid Id,
  string Name,
  string? Description,
  Guid DatasourceId,
  Guid OwnerUserId,
  SavedQueryRevision CurrentRevision,
  IReadOnlyList<SavedQueryRevision> Revisions,
  IReadOnlyList<string> Tags,
  DateTimeOffset CreatedAt,
  DateTimeOffset UpdatedAt);

public sealed class SavedQueryService(
  QueryPilotDbContext db,
  IAuditLogWriter audit) : ISavedQueryService
{
  public async Task<SavedQuery> PublishAsync(
    Guid tenantId,
    Guid ownerUserId,
    string name,
    string? description,
    Guid datasourceId,
    string sqlText,
    IReadOnlyList<QueryParameter> parameters,
    IReadOnlyList<string>? tags,
    Guid correlationId,
    CancellationToken ct = default)
  {
    var first = SavedQueryRevision.Create(
      Guid.Empty, 1, sqlText, Serialize(parameters), ownerUserId, "Initial revision");
    var sq = SavedQuery.Create(tenantId, name, description, datasourceId, ownerUserId, first);
    if (tags is { Count: > 0 })
    {
      foreach (var t in tags) sq.AddTag(t);
    }
    db.SavedQueries.Add(sq);
    await db.SaveChangesAsync(ct).ConfigureAwait(false);
    // Re-add the revision now that the saved query id is known.
    var saved = db.SavedQueries.Local.First();
    var rev = SavedQueryRevision.Create(saved.Id, 1, sqlText, Serialize(parameters), ownerUserId, "Initial revision");
    saved.AddRevision(rev);
    db.SavedQueryRevisions.Add(rev);
    await db.SaveChangesAsync(ct).ConfigureAwait(false);

    var payload = JsonSerializer.SerializeToDocument(new
    {
      saved_query_id = saved.Id,
      name = saved.Name,
      datasource_id = saved.DatasourceId,
      revision_id = rev.Id,
      revision_number = rev.RevisionNumber,
      owner_user_id = ownerUserId,
      parameter_count = parameters.Count,
    });
    db.OutboxEvents.Add(OutboxEvent.Create(saved.Id, "querypilot.v1.saved_query.published", payload));
    await db.SaveChangesAsync(ct).ConfigureAwait(false);

    await audit.WriteAsync(AuditLogEntry.Create(
      tenantId, "saved_query.publish", AuditOutcome.Success,
      actorUserId: ownerUserId,
      resourceType: "saved_query", resourceId: saved.Id,
      details: JsonSerializer.SerializeToDocument(new { revision_number = 1 }),
      correlationId: correlationId), ct).ConfigureAwait(false);

    return saved;
  }

  public async Task<SavedQueryRevision> AddRevisionAsync(
    Guid tenantId,
    Guid userId,
    Guid savedQueryId,
    string sqlText,
    IReadOnlyList<QueryParameter> parameters,
    string? changeNote,
    Guid correlationId,
    CancellationToken ct = default)
  {
    var sq = await db.SavedQueries
      .Include(s => s.Revisions)
      .FirstOrDefaultAsync(s => s.Id == savedQueryId && s.TenantId == tenantId, ct)
      .ConfigureAwait(false);
    if (sq is null) throw new InvalidOperationException("Saved query not found.");

    var nextNumber = sq.Revisions.Count == 0 ? 1 : sq.Revisions.Max(r => r.RevisionNumber) + 1;
    var rev = SavedQueryRevision.Create(
      sq.Id, nextNumber, sqlText, Serialize(parameters), userId, changeNote);
    sq.AddRevision(rev);
    db.SavedQueryRevisions.Add(rev);

    var payload = JsonSerializer.SerializeToDocument(new
    {
      saved_query_id = sq.Id,
      revision_id = rev.Id,
      revision_number = rev.RevisionNumber,
    });
    db.OutboxEvents.Add(OutboxEvent.Create(sq.Id, "querypilot.v1.saved_query.revision_added", payload));
    await db.SaveChangesAsync(ct).ConfigureAwait(false);

    await audit.WriteAsync(AuditLogEntry.Create(
      tenantId, "saved_query.revision_added", AuditOutcome.Success,
      actorUserId: userId,
      resourceType: "saved_query", resourceId: sq.Id,
      details: JsonSerializer.SerializeToDocument(new { revision_number = nextNumber }),
      correlationId: correlationId), ct).ConfigureAwait(false);

    return rev;
  }

  public async Task<IReadOnlyList<SavedQuerySummary>> ListAsync(
    Guid tenantId,
    Guid? datasourceId,
    string? tag,
    string? q,
    int limit,
    CancellationToken ct = default)
  {
    var query = db.SavedQueries
      .AsNoTracking()
      .Where(s => s.TenantId == tenantId);
    if (datasourceId.HasValue) query = query.Where(s => s.DatasourceId == datasourceId.Value);
    if (!string.IsNullOrEmpty(tag)) query = query.Where(s => s.Tags.Any(t => t.Tag == tag));
    if (!string.IsNullOrEmpty(q)) query = query.Where(s => s.Name.Contains(q));
    var items = await query
      .OrderByDescending(s => s.UpdatedAt)
      .Take(Math.Clamp(limit, 1, 200))
      .ToListAsync(ct).ConfigureAwait(false);
    return items
      .Select(s => new SavedQuerySummary(
        s.Id, s.Name, s.Description, s.DatasourceId, s.OwnerUserId, s.CreatedAt, s.UpdatedAt,
        s.Tags.Select(t => t.Tag).ToList()))
      .ToList();
  }

  public async Task<SavedQueryDetail?> GetAsync(
    Guid tenantId,
    Guid savedQueryId,
    CancellationToken ct = default)
  {
    var sq = await db.SavedQueries
      .Include(s => s.Revisions)
      .Include(s => s.Tags)
      .AsNoTracking()
      .FirstOrDefaultAsync(s => s.Id == savedQueryId && s.TenantId == tenantId, ct)
      .ConfigureAwait(false);
    if (sq is null) return null;
    var current = sq.Revisions.FirstOrDefault(r => r.Id == sq.CurrentRevisionId)
                  ?? sq.Revisions.OrderByDescending(r => r.RevisionNumber).First();
    return new SavedQueryDetail(
      sq.Id, sq.Name, sq.Description, sq.DatasourceId, sq.OwnerUserId,
      current,
      sq.Revisions.OrderByDescending(r => r.RevisionNumber).ToList(),
      sq.Tags.Select(t => t.Tag).ToList(),
      sq.CreatedAt, sq.UpdatedAt);
  }

  private static JsonDocument Serialize(IReadOnlyList<QueryParameter> parameters) =>
    JsonSerializer.SerializeToDocument(parameters.Select(p => new
    {
      name = p.Name,
      type = p.Type,
      required = p.Required,
      @default = p.Default,
    }));
}
