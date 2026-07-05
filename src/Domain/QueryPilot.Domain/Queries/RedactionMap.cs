using System;

namespace QueryPilot.Domain.Queries;

/// <summary>
/// Reversible mapping of redacted tokens (e.g. &lt;EMAIL_TOKEN&gt;) to the
/// original PII values. Encrypted at rest with the tenant's CMK and
/// referenced by id from the <see cref="QueryRequest"/>. The map is
/// restored only on the result-rendering path; never in logs or in the
/// agent prompt (REQ-NL2SQL-FR-016).
/// </summary>
public sealed class RedactionMap
{
  public Guid Id { get; private set; } = Guid.NewGuid();
  public Guid TenantId { get; private set; }
  public byte[] EncryptedMap { get; private set; } = Array.Empty<byte>();
  public DateTimeOffset ExpiresAt { get; private set; }
  public DateTimeOffset CreatedAt { get; private set; } = DateTimeOffset.UtcNow;

  private static readonly TimeSpan MaxLifetime = TimeSpan.FromHours(24);

  private RedactionMap() { }

  public static RedactionMap Create(Guid tenantId, byte[] encryptedMap, DateTimeOffset now)
  {
    if (tenantId == Guid.Empty) throw new ArgumentException("tenantId required.", nameof(tenantId));
    if (encryptedMap.Length == 0) throw new ArgumentException("encryptedMap required.", nameof(encryptedMap));
    return new RedactionMap
    {
      TenantId = tenantId,
      EncryptedMap = encryptedMap,
      CreatedAt = now,
      ExpiresAt = now.Add(MaxLifetime),
    };
  }
}
