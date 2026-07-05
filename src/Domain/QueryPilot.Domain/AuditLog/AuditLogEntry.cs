using System;
using System.Text.Json;

namespace QueryPilot.Domain.AuditLog;

/// <summary>
/// Append-only audit entry. The application forbids UPDATE/DELETE; raw
/// SQL and raw question text are NEVER stored — only hashes and
/// pre-redaction summaries. See data-model.md §AuditLogEntry and
/// 0001_rls.sql for the asymmetric RLS policy.
/// </summary>
public sealed class AuditLogEntry
{
  public Guid Id { get; private set; } = Guid.NewGuid();
  public Guid TenantId { get; private set; }
  public Guid? ActorUserId { get; private set; }
  public string Action { get; private set; } = string.Empty;
  public string? ResourceType { get; private set; }
  public Guid? ResourceId { get; private set; }
  public AuditOutcome Outcome { get; private set; }
  public JsonDocument Details { get; private set; } = JsonDocument.Parse("{}");
  public Guid? CorrelationId { get; private set; }
  public DateTimeOffset CreatedAt { get; private set; } = DateTimeOffset.UtcNow;

  private AuditLogEntry() { }

  public static AuditLogEntry Create(
    Guid tenantId,
    string action,
    AuditOutcome outcome,
    Guid? actorUserId = null,
    string? resourceType = null,
    Guid? resourceId = null,
    JsonDocument? details = null,
    Guid? correlationId = null)
  {
    if (tenantId == Guid.Empty) throw new ArgumentException("tenantId required.", nameof(tenantId));
    if (string.IsNullOrWhiteSpace(action)) throw new ArgumentException("action required.", nameof(action));

    return new AuditLogEntry
    {
      TenantId = tenantId,
      Action = action,
      Outcome = outcome,
      ActorUserId = actorUserId,
      ResourceType = resourceType,
      ResourceId = resourceId,
      Details = details ?? JsonDocument.Parse("{}"),
      CorrelationId = correlationId,
    };
  }
}

public enum AuditOutcome
{
  Success,
  Denied,
  Failed,
}
