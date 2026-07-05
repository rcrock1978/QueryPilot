using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Threading;
using System.Threading.Tasks;

namespace QueryPilot.Execution.Connectors;

/// <summary>
/// Anti-corruption layer for datasource connectivity. Per Constitution
/// II, every engine-specific SDK lives behind this interface. The QES
/// only ever depends on <see cref="IDatasourceConnector"/>; it never
/// imports Npgsql, Snowflake.Data, etc. directly.
/// </summary>
public interface IDatasourceConnector
{
  DatasourceEngineKind Engine { get; }

  /// <summary>Open a short-lived connection. The caller owns disposal.</summary>
  Task<DbConnection> OpenConnectionAsync(
    DatasourceConnectionDescriptor descriptor,
    CancellationToken ct = default);

  /// <summary>Read column metadata for the engine (used by schema ingestion).</summary>
  Task<IReadOnlyList<DatasourceColumnInfo>> ListColumnsAsync(
    DbConnection connection,
    CancellationToken ct = default);

  /// <summary>Run a read-only SQL with a hard timeout. Returns rows + per-column type names.</summary>
  Task<QueryExecutionResult> ExecuteReadOnlyAsync(
    DbConnection connection,
    string sql,
    TimeSpan timeout,
    CancellationToken ct = default);

  /// <summary>Run an EXPLAIN-style dry run.</summary>
  Task<DryRunResult> DryRunAsync(
    DbConnection connection,
    string sql,
    CancellationToken ct = default);
}

public enum DatasourceEngineKind
{
  Postgres,
  Snowflake,
  BigQuery,
  SqlServer,
}

public sealed record DatasourceConnectionDescriptor(
  string Host,
  int Port,
  string DatabaseName,
  string User,
  string Password,
  IReadOnlyDictionary<string, string>? Properties = null);

public sealed record DatasourceColumnInfo(
  string Schema,
  string Table,
  string Column,
  string DataType,
  bool Nullable,
  bool IsPii,
  string? Comment);

public sealed record QueryExecutionResult(
  IReadOnlyList<string> ColumnNames,
  IReadOnlyList<string> ColumnTypes,
  IReadOnlyList<object?[]> Rows,
  int RowCount,
  TimeSpan Duration);

public sealed record DryRunResult(
  int EstimatedRowCount,
  decimal EstimatedCostUsd,
  string ExplainPlan);
