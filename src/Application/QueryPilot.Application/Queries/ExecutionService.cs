using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using QueryPilot.Domain.Datasources;
using QueryPilot.Domain.Queries;
using QueryPilot.Domain.Tenants;
using QueryPilot.Execution;
using QueryPilot.Infrastructure.Persistence;

namespace QueryPilot.Application.Queries;

public interface IExecutionService
{
  Task<ExecutionOutcome> ExecuteAsync(
    Guid tenantId,
    Guid userId,
    Guid queryRequestId,
    IReadOnlyDictionary<string, object>? parameters,
    Guid correlationId,
    CancellationToken ct = default);
}

public sealed record ExecutionOutcome(
  bool Success,
  ExecutionResult? Result,
  string? ErrorCode,
  string? ErrorMessage);

public sealed record ExecutionResult(
  Guid ExecutionId,
  IReadOnlyList<ExecutionColumn> Columns,
  IReadOnlyList<object?[]> Rows,
  int RowCount,
  int DurationMs,
  IReadOnlyList<Guid> PolicyIdsApplied);

public sealed record ExecutionColumn(string Name, string Type);

public sealed class ExecutionService(
  QueryPilotDbContext db,
  IQueryExecutionService qes,
  IAuditLogWriter audit) : IExecutionService
{
  public async Task<ExecutionOutcome> ExecuteAsync(
    Guid tenantId,
    Guid userId,
    Guid queryRequestId,
    IReadOnlyDictionary<string, object>? parameters,
    Guid correlationId,
    CancellationToken ct = default)
  {
    var request = await db.QueryRequests
      .Include(r => r.GeneratedQueries)
      .FirstOrDefaultAsync(r => r.Id == queryRequestId && r.TenantId == tenantId, ct)
      .ConfigureAwait(false);
    if (request is null)
    {
      return new ExecutionOutcome(false, null, "not_found", "Query not found.");
    }
    if (request.Status != QueryStatus.Generated)
    {
      return new ExecutionOutcome(false, null, "conflict",
        $"Query is in status {request.Status}; only 'generated' queries can be executed.");
    }
    var gen = request.GeneratedQueries.FirstOrDefault();
    if (gen is null)
    {
      return new ExecutionOutcome(false, null, "not_found", "Generated query missing.");
    }
    if (gen.ValidationStatus == ValidationStatus.Failed)
    {
      return new ExecutionOutcome(false, null, "policy_violation", "Query failed validation.");
    }

    // Resolve active policies (for audit + column projection) and
    // hand off to QES.
    var policies = await db.AccessPolicies
      .Where(p => p.TenantId == tenantId
                  && p.DatasourceId == request.DatasourceId
                  && p.Enabled)
      .ToListAsync(ct).ConfigureAwait(false);

    var columnNames = new List<string>();
    var outcome = await qes.ExecuteAsync(
      new QueryExecutionRequest(
        TenantId: tenantId,
        UserId: userId,
        DatasourceId: request.DatasourceId,
        SqlText: gen.SqlText,
        RequestedColumns: columnNames,
        CorrelationId: correlationId.ToString()),
      ct).ConfigureAwait(false);

    if (!outcome.Success || outcome.Result is null)
    {
      await audit.WriteAsync(QueryPilot.Domain.AuditLog.AuditLogEntry.Create(
        tenantId, "query.execute", QueryPilot.Domain.AuditLog.AuditOutcome.Failed,
        actorUserId: userId,
        resourceType: "query_request", resourceId: request.Id,
        details: JsonSerializer.SerializeToDocument(new { code = outcome.ErrorCode }),
        correlationId: correlationId), ct).ConfigureAwait(false);

      return new ExecutionOutcome(false, null, outcome.ErrorCode, outcome.ErrorMessage);
    }

    request.MoveToExecuted();
    await db.SaveChangesAsync(ct).ConfigureAwait(false);

    var columns = outcome.Result.ColumnNames
      .Select((name, i) => new ExecutionColumn(name, outcome.Result.ColumnTypes[i]))
      .ToList();

    var result = new ExecutionResult(
      ExecutionId: Guid.NewGuid(),
      Columns: columns,
      Rows: outcome.Result.Rows,
      RowCount: outcome.Result.RowCount,
      DurationMs: (int)outcome.Result.Duration.TotalMilliseconds,
      PolicyIdsApplied: policies.Select(p => p.Id).ToList());

    await audit.WriteAsync(QueryPilot.Domain.AuditLog.AuditLogEntry.Create(
      tenantId, "query.execute", QueryPilot.Domain.AuditLog.AuditOutcome.Success,
      actorUserId: userId,
      resourceType: "query_request", resourceId: request.Id,
      details: JsonSerializer.SerializeToDocument(new
      {
        row_count = result.RowCount,
        duration_ms = result.DurationMs,
        policy_ids = result.PolicyIdsApplied,
      }),
      correlationId: correlationId), ct).ConfigureAwait(false);

    return new ExecutionOutcome(true, result, null, null);
  }
}
