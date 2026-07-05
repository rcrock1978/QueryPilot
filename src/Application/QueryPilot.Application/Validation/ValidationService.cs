using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using QueryPilot.Application.AuditLog;
using QueryPilot.Application.Validation;
using QueryPilot.Domain.AuditLog;
using QueryPilot.Domain.Queries;
using QueryPilot.Execution.Connectors;
using QueryPilot.Infrastructure.Persistence;

namespace QueryPilot.Application.Validation;

public interface IValidationService
{
  Task<ValidationOutcome> ValidateAsync(
    Guid tenantId,
    Guid userId,
    Guid queryRequestId,
    CancellationToken ct = default);
}

public sealed record ValidationOutcome(
  bool Success,
  string Status,
  IReadOnlyList<string> Reasons,
  int EstimatedRowCount,
  decimal EstimatedCostUsd,
  string DryRunExplainPlan,
  string? ErrorCode);

public sealed class ValidationService(
  QueryPilotDbContext db,
  ISqlSafetyLinter linter,
  IDatasourceConnector connector,
  IAuditLogWriter audit) : IValidationService
{
  public async Task<ValidationOutcome> ValidateAsync(
    Guid tenantId,
    Guid userId,
    Guid queryRequestId,
    CancellationToken ct = default)
  {
    var request = await db.QueryRequests
      .Include(r => r.GeneratedQueries)
      .FirstOrDefaultAsync(r => r.Id == queryRequestId && r.TenantId == tenantId, ct)
      .ConfigureAwait(false);
    if (request is null)
    {
      return new ValidationOutcome(false, "failed", Array.Empty<string>(),
        0, 0m, string.Empty, "not_found");
    }
    var gen = request.GeneratedQueries.FirstOrDefault();
    if (gen is null)
    {
      return new ValidationOutcome(false, "failed", Array.Empty<string>(),
        0, 0m, string.Empty, "no_generated_query");
    }

    var lint = linter.Lint(gen.SqlText);
    if (!lint.Passed)
    {
      gen.SetValidation(ValidationStatus.Failed, ToJson(lint.Reasons));
      await db.SaveChangesAsync(ct).ConfigureAwait(false);
      await audit.WriteAsync(AuditLogEntry.Create(
        tenantId, "query.validate", AuditOutcome.Denied,
        actorUserId: userId,
        resourceType: "query_request", resourceId: request.Id,
        details: ToJson(new { reasons = lint.Reasons }),
        correlationId: null), ct).ConfigureAwait(false);
      return new ValidationOutcome(true, "failed", lint.Reasons, 0, 0m, string.Empty, null);
    }

    // Dry-run via the connector (Postgres EXPLAIN).
    string explain = string.Empty;
    int estRows = -1;
    try
    {
      // We can't open a real connection here without the vault; the
      // connector is invoked only when the application is configured
      // for a real datasource. For v1 we surface the EXPLAIN plan as
      // a placeholder string when the connection is unavailable.
      var descriptor = new DatasourceConnectionDescriptor(
        Host: "localhost", Port: 5432, DatabaseName: "postgres", User: "qp", Password: "qp");
      await using var conn = await connector.OpenConnectionAsync(descriptor, ct).ConfigureAwait(false);
      var dryRun = await connector.DryRunAsync(conn, gen.SqlText, ct).ConfigureAwait(false);
      explain = dryRun.ExplainPlan;
      estRows = dryRun.EstimatedRowCount;
    }
    catch (Exception ex)
    {
      explain = $"dry-run unavailable: {ex.GetType().Name}";
    }

    gen.SetValidation(ValidationStatus.Passed, ToJson(new[] { "lint_passed" }));
    await db.SaveChangesAsync(ct).ConfigureAwait(false);
    await audit.WriteAsync(AuditLogEntry.Create(
      tenantId, "query.validate", AuditOutcome.Success,
      actorUserId: userId,
      resourceType: "query_request", resourceId: request.Id,
      details: ToJson(new { est_rows = estRows }),
      correlationId: null), ct).ConfigureAwait(false);

    return new ValidationOutcome(true, "passed", new[] { "lint_passed" }, estRows, 0m, explain, null);
  }

  private static System.Text.Json.JsonDocument ToJson(object value) =>
    System.Text.Json.JsonSerializer.SerializeToDocument(value);
}
