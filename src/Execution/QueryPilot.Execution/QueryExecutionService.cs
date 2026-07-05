using System.Threading;
using System.Threading.Tasks;
using Azure;
using Azure.Security.KeyVault.Secrets;
using Microsoft.Extensions.Logging;
using QueryPilot.Execution.Connectors;
using QueryPilot.Execution.Policy;
using QueryPilot.Execution.VaultLookup;
using QueryPilot.Infrastructure.Persistence;

namespace QueryPilot.Execution;

/// <summary>
/// Query Execution Service. The single component that opens
/// connections to registered datasources. All other components must call
/// QES — there is no other path to a datasource. This makes the policy
/// wrapper, the vault lookup, the audit trail, and the resilience
/// policies impossible to bypass.
/// </summary>
public interface IQueryExecutionService
{
  Task<QueryExecutionOutcome> ExecuteAsync(
    QueryExecutionRequest request,
    CancellationToken ct = default);
}

public sealed record QueryExecutionRequest(
  Guid TenantId,
  Guid UserId,
  Guid DatasourceId,
  string SqlText,
  IReadOnlyList<string> RequestedColumns,
  string CorrelationId);

public sealed record QueryExecutionOutcome(
  bool Success,
  QueryExecutionResult? Result,
  PolicyWrapper? AppliedWrapper,
  string? ErrorCode,
  string? ErrorMessage);

public sealed class QueryExecutionService(
  QueryPilotDbContext db,
  IDatasourceConnector connector,
  IPolicyQueryBuilder policyBuilder,
  IVaultLookup vaultLookup,
  ILogger<QueryExecutionService> logger) : IQueryExecutionService
{
  public async Task<QueryExecutionOutcome> ExecuteAsync(
    QueryExecutionRequest request,
    CancellationToken ct = default)
  {
    var sw = System.Diagnostics.Stopwatch.StartNew();

    var datasource = await db.Datasources.FindAsync(new object?[] { request.DatasourceId }, ct)
      .ConfigureAwait(false);
    if (datasource is null || datasource.TenantId != request.TenantId)
    {
      return new QueryExecutionOutcome(false, null, null, "datasource_not_found", "Datasource not found.");
    }
    if (datasource.Status != DatasourceStatus.Active)
    {
      return new QueryExecutionOutcome(false, null, null, "datasource_unavailable", "Datasource is not active.");
    }

    var secret = await vaultLookup.GetConnectionStringAsync(
      datasource.CredentialRef, request.TenantId, ct).ConfigureAwait(false);

    // Apply policies
    var policies = await db.AccessPolicies
      .Where(p => p.TenantId == request.TenantId
                  && p.DatasourceId == request.DatasourceId
                  && p.Enabled)
      .ToListAsync(ct)
      .ConfigureAwait(false);
    var wrapper = policyBuilder.Build(policies.ToArray(), request.RequestedColumns.ToArray());

    var finalSql = wrapper.WrapperSql + request.SqlText;
    var descriptor = ParseConnectionString(secret, datasource.Engine);
    await using var conn = await connector.OpenConnectionAsync(descriptor, ct).ConfigureAwait(false);
    try
    {
      var result = await connector.ExecuteReadOnlyAsync(
        conn, finalSql, TimeSpan.FromSeconds(30), ct).ConfigureAwait(false);
      sw.Stop();
      logger.LogInformation(
        "Executed query in {DurationMs}ms with {RowCount} rows for tenant {TenantId}",
        sw.ElapsedMilliseconds, result.RowCount, request.TenantId);
      return new QueryExecutionOutcome(true, result, wrapper, null, null);
    }
    catch (Exception ex)
    {
      sw.Stop();
      logger.LogWarning(ex, "Query execution failed for tenant {TenantId}", request.TenantId);
      return new QueryExecutionOutcome(false, null, wrapper, "datasource_error", ex.Message);
    }
  }

  private static DatasourceConnectionDescriptor ParseConnectionString(
    string secret, DatasourceEngine engine)
  {
    if (engine != DatasourceEngine.Postgres)
    {
      throw new NotSupportedException($"Engine {engine} not yet supported in v1.");
    }
    var builder = new Npgsql.NpgsqlConnectionStringBuilder(secret);
    return new DatasourceConnectionDescriptor(
      Host: builder.Host ?? string.Empty,
      Port: builder.Port,
      DatabaseName: builder.Database ?? string.Empty,
      User: builder.Username ?? string.Empty,
      Password: builder.Password ?? string.Empty);
  }
}
