using System;
using System.Text.Json;
using Pgvector;

namespace QueryPilot.Domain.Datasources;

/// <summary>
/// Snapshot of a datasource's catalog used for retrieval and grounding.
/// </summary>
public sealed class SchemaMetadata
{
  public Guid Id { get; private set; } = Guid.NewGuid();
  public Guid DatasourceId { get; private set; }
  public DateTimeOffset IngestedAt { get; private set; } = DateTimeOffset.UtcNow;
  public int TableCount { get; private set; }
  public int ColumnCount { get; private set; }
  public JsonDocument RawManifest { get; private set; } = JsonDocument.Parse("{}");
  public string ContentHash { get; private set; } = string.Empty;

  private SchemaMetadata() { }

  public static SchemaMetadata Create(
    Guid datasourceId,
    int tableCount,
    int columnCount,
    JsonDocument rawManifest,
    string contentHash)
  {
    if (datasourceId == Guid.Empty) throw new ArgumentException("datasourceId required.", nameof(datasourceId));
    if (string.IsNullOrWhiteSpace(contentHash)) throw new ArgumentException("contentHash required.", nameof(contentHash));

    return new SchemaMetadata
    {
      DatasourceId = datasourceId,
      TableCount = tableCount,
      ColumnCount = columnCount,
      RawManifest = rawManifest,
      ContentHash = contentHash,
    };
  }
}

public sealed class SchemaEmbedding
{
  public Guid Id { get; private set; } = Guid.NewGuid();
  public Guid DatasourceId { get; private set; }
  public SchemaEmbeddingKind Kind { get; private set; }
  public string RefName { get; private set; } = string.Empty;
  public string Text { get; private set; } = string.Empty;
  public Vector Embedding { get; private set; } = new Vector(new float[0]);
  public string Model { get; private set; } = string.Empty;
  public DateTimeOffset CreatedAt { get; private set; } = DateTimeOffset.UtcNow;

  private SchemaEmbedding() { }

  public static SchemaEmbedding Create(
    Guid datasourceId,
    SchemaEmbeddingKind kind,
    string refName,
    string text,
    Vector embedding,
    string model)
  {
    if (datasourceId == Guid.Empty) throw new ArgumentException("datasourceId required.", nameof(datasourceId));
    if (string.IsNullOrWhiteSpace(refName)) throw new ArgumentException("refName required.", nameof(refName));
    if (string.IsNullOrWhiteSpace(model)) throw new ArgumentException("model required.", nameof(model));

    return new SchemaEmbedding
    {
      DatasourceId = datasourceId,
      Kind = kind,
      RefName = refName,
      Text = text,
      Embedding = embedding,
      Model = model,
    };
  }
}

public enum SchemaEmbeddingKind
{
  Table,
  Column,
  Comment,
}
