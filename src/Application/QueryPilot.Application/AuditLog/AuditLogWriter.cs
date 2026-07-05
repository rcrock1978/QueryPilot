using System;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using QueryPilot.Domain.AuditLog;
using QueryPilot.Infrastructure.Persistence;

namespace QueryPilot.Application.AuditLog;

/// <summary>
/// Writes append-only audit entries. The application layer forbids
/// UPDATE/DELETE on <c>audit_log_entry</c>; see data-model.md and
/// 0001_rls.sql. Implementations MUST NOT include raw SQL or raw
/// question text in <c>details</c>; only hashes and pre-redaction
/// summaries (REQ-NL2SQL-FR-006).
/// </summary>
public interface IAuditLogWriter
{
  Task WriteAsync(AuditLogEntry entry, CancellationToken ct = default);
}

public sealed class AuditLogWriter(QueryPilotDbContext db) : IAuditLogWriter
{
  public async Task WriteAsync(AuditLogEntry entry, CancellationToken ct = default)
  {
    ArgumentNullException.ThrowIfNull(entry);

    if (string.IsNullOrWhiteSpace(entry.Action))
    {
      throw new ArgumentException("Audit log action is required.", nameof(entry));
    }

    if (entry.Outcome is not (AuditOutcome.Success or AuditOutcome.Denied or AuditOutcome.Failed))
    {
      throw new ArgumentException("Invalid audit outcome.", nameof(entry));
    }

    if (string.IsNullOrEmpty(entry.Id.ToString()))
    {
      throw new InvalidOperationException("Audit log entry id is required.");
    }

    await db.AuditLog.AddAsync(entry, ct).ConfigureAwait(false);
    await db.SaveChangesAsync(ct).ConfigureAwait(false);
  }
}
