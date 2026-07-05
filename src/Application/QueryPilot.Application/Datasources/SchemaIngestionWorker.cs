using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Pgvector;
using QueryPilot.Domain.Datasources;
using QueryPilot.Execution.Connectors;
using QueryPilot.Infrastructure.Persistence;

namespace QueryPilot.Application.Datasources;

/// <summary>
/// Periodically ingests schema metadata and embeddings for active
/// datasources. Triggered by the registration event and by a periodic
/// timer; emits <c>datasource.schema_ingested</c> through the outbox.
/// </summary>
public sealed class SchemaIngestionWorker(
  QueryPilotDbContext db,
  IDatasourceConnector connector,
  IModelProviderAdapter modelProvider,
  ILogger<SchemaIngestionWorker> logger) : BackgroundService
{
  private static readonly TimeSpan Interval = TimeSpan.FromMinutes(15);

  protected override async Task ExecuteAsync(CancellationToken stoppingToken)
  {
    while (!stoppingToken.IsCancellationRequested)
    {
      try
      {
        await IngestAllActiveAsync(stoppingToken).ConfigureAwait(false);
      }
      catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
      catch (Exception ex)
      {
        logger.LogError(ex, "Schema ingestion cycle failed");
      }

      try
      {
        await Task.Delay(Interval, stoppingToken).ConfigureAwait(false);
      }
      catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
      {
        break;
      }
    }
  }

  private async Task IngestAllActiveAsync(CancellationToken ct)
  {
    var datasources = await db.Datasources
      .Where(d => d.Status == DatasourceStatus.Active)
      .ToListAsync(ct)
      .ConfigureAwait(false);

    foreach (var ds in datasources)
    {
      await IngestOneAsync(ds, ct).ConfigureAwait(false);
    }
  }

  private async Task IngestOneAsync(Datasource ds, CancellationToken ct)
  {
    // The MVP connects with a placeholder credential; production
    // implementation will resolve via IVaultLookup.
    var descriptor = new DatasourceConnectionDescriptor(
      Host: "localhost", Port: 5432, DatabaseName: "postgres",
      User: "qp", Password: "qp");
    await using var conn = await connector.OpenConnectionAsync(descriptor, ct).ConfigureAwait(false);
    var columns = await connector.ListColumnsAsync(conn, ct).ConfigureAwait(false);

    var manifest = JsonSerializer.SerializeToDocument(columns);
    var contentHash = ComputeHash(manifest.RootElement.GetRawText());

    var meta = SchemaMetadata.Create(ds.Id, columns.Select(c => c.Table).Distinct().Count(),
      columns.Count, manifest, contentHash);
    db.SchemaMetadata.Add(meta);

    foreach (var c in columns)
    {
      var text = $"{c.Schema}.{c.Table}.{c.Column} ({c.DataType}) {c.Comment ?? string.Empty}".Trim();
      var embedding = await modelProvider.EmbedAsync(text, ct).ConfigureAwait(false);
      var vec = new Vector(embedding.Select(f => (float)f).ToArray());
      db.SchemaEmbeddings.Add(SchemaEmbedding.Create(ds.Id, SchemaEmbeddingKind.Column, $"{c.Schema}.{c.Table}.{c.Column}", text, vec, "text-embedding-3-large"));
    }

    ds.MarkSchemaIngested();
    await db.SaveChangesAsync(ct).ConfigureAwait(false);
  }

  private static string ComputeHash(string content)
  {
    using var sha = SHA256.Create();
    var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(content));
    return "sha256:" + Convert.ToHexString(bytes).ToLowerInvariant();
  }
}

/// <summary>
/// Adapter for the Python embedding model. Bridges .NET code to the
/// agent service's <c>embed</c> gRPC method. The full implementation
/// is wired in a follow-up; the MVP uses an HTTP POST to the agent's
/// <c>/v1/embed</c> endpoint.
/// </summary>
public interface IModelProviderAdapter
{
  Task<IReadOnlyList<float>> EmbedAsync(string text, CancellationToken ct = default);
}
