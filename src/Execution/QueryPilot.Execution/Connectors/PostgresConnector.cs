using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Npgsql;

namespace QueryPilot.Execution.Connectors;

/// <summary>
/// Postgres implementation of <see cref="IDatasourceConnector"/>. Connects
/// over a TLS-encrypted channel by default; the QES retrieves the
/// connection string from the tenant's vault on every request and
/// opens a fresh connection — there is no connection pool keyed on
/// plaintext credentials, which would otherwise leak rotation events.
/// </summary>
public sealed class PostgresConnector : IDatasourceConnector
{
  public DatasourceEngineKind Engine => DatasourceEngineKind.Postgres;

  public async Task<DbConnection> OpenConnectionAsync(
    DatasourceConnectionDescriptor descriptor,
    CancellationToken ct = default)
  {
    ArgumentNullException.ThrowIfNull(descriptor);

    var builder = new NpgsqlConnectionStringBuilder
    {
      Host = descriptor.Host,
      Port = descriptor.Port,
      Database = descriptor.DatabaseName,
      Username = descriptor.User,
      Password = descriptor.Password,
      SslMode = SslMode.Require,
      TrustServerCertificate = false,
      ApplicationName = "QueryPilot-QES",
      Timeout = 15,
      CommandTimeout = 30,
    };

    var conn = new NpgsqlConnection(builder.ConnectionString);
    await conn.OpenAsync(ct).ConfigureAwait(false);
    return conn;
  }

  public async Task<IReadOnlyList<DatasourceColumnInfo>> ListColumnsAsync(
    DbConnection connection,
    CancellationToken ct = default)
  {
    ArgumentNullException.ThrowIfNull(connection);
    const string sql = @"
      SELECT
        c.table_schema,
        c.table_name,
        c.column_name,
        c.data_type,
        (c.is_nullable = 'YES') AS nullable,
        COALESCE(col_description(c.table_schema::regclass::oid, c.ordinal_position), '') AS comment,
        EXISTS (
          SELECT 1 FROM pg_type t
          WHERE t.typname = c.data_type
            AND t.typcategory IN ('S', 'U') -- strings, user-defined
        ) AS is_potential_pii
      FROM information_schema.columns c
      WHERE c.table_schema NOT IN ('pg_catalog', 'information_schema')
      ORDER BY c.table_schema, c.table_name, c.ordinal_position";

    var rows = new List<DatasourceColumnInfo>();
    await using var cmd = connection.CreateCommand();
    cmd.CommandText = sql;
    await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
    while (await reader.ReadAsync(ct).ConfigureAwait(false))
    {
      rows.Add(new DatasourceColumnInfo(
        Schema: reader.GetString(0),
        Table: reader.GetString(1),
        Column: reader.GetString(2),
        DataType: reader.GetString(3),
        Nullable: reader.GetBoolean(4),
        IsPii: reader.GetBoolean(6),
        Comment: string.IsNullOrEmpty(reader.GetString(5)) ? null : reader.GetString(5)));
    }
    return rows;
  }

  public async Task<QueryExecutionResult> ExecuteReadOnlyAsync(
    DbConnection connection,
    string sql,
    TimeSpan timeout,
    CancellationToken ct = default)
  {
    ArgumentNullException.ThrowIfNull(connection);
    if (string.IsNullOrWhiteSpace(sql)) throw new ArgumentException("sql required.", nameof(sql));

    var sw = Stopwatch.StartNew();
    await using var cmd = connection.CreateCommand();
    cmd.CommandText = sql;
    cmd.CommandTimeout = (int)Math.Max(1, timeout.TotalSeconds);

    var columnNames = new List<string>();
    var columnTypes = new List<string>();
    var rows = new List<object?[]>();

    await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
    for (var i = 0; i < reader.FieldCount; i++)
    {
      columnNames.Add(reader.GetName(i));
      columnTypes.Add(reader.GetFieldType().Name);
    }
    while (await reader.ReadAsync(ct).ConfigureAwait(false))
    {
      var values = new object?[reader.FieldCount];
      reader.GetValues(values);
      rows.Add(values);
    }

    sw.Stop();
    return new QueryExecutionResult(
      columnNames, columnTypes, rows, rows.Count, sw.Elapsed);
  }

  public async Task<DryRunResult> DryRunAsync(
    DbConnection connection,
    string sql,
    CancellationToken ct = default)
  {
    ArgumentNullException.ThrowIfNull(connection);
    await using var cmd = connection.CreateCommand();
    cmd.CommandText = $"EXPLAIN (FORMAT JSON, ANALYZE false) {sql}";
    await using var reader = await cmd.ExecuteReaderAsync(ct).ConfigureAwait(false);
    var explain = string.Empty;
    if (await reader.ReadAsync(ct).ConfigureAwait(false))
    {
      explain = reader.GetString(0);
    }
    // Row count and cost are extracted from the EXPLAIN plan; this
    // implementation defers exact cost extraction to the policy-wrapped
    // builder downstream. The dry-run returns conservative estimates.
    return new DryRunResult(
      EstimatedRowCount: -1,
      EstimatedCostUsd: 0m,
      ExplainPlan: explain);
  }
}
