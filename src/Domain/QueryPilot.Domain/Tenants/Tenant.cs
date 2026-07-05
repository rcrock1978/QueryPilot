using System;
using System.Text.RegularExpressions;

namespace QueryPilot.Domain.Tenants;

/// <summary>
/// Tenant is the root isolation unit. Every other entity carries a
/// tenant_id (directly or transitively). See data-model.md §Tenant.
/// </summary>
public sealed class Tenant
{
  public Guid Id { get; private set; } = Guid.NewGuid();
  public string Name { get; private set; } = string.Empty;
  public string Slug { get; private set; } = string.Empty;
  public TenantStatus Status { get; private set; } = TenantStatus.Active;
  public DateTimeOffset CreatedAt { get; private set; } = DateTimeOffset.UtcNow;
  public DateTimeOffset UpdatedAt { get; private set; } = DateTimeOffset.UtcNow;

  private static readonly Regex SlugRegex =
    new("^[a-z0-9](-?[a-z0-9]){1,38}$", RegexOptions.Compiled);

  private Tenant() { }

  public static Tenant Create(string name, string slug)
  {
    if (string.IsNullOrWhiteSpace(name))
    {
      throw new ArgumentException("Tenant name is required.", nameof(name));
    }
    if (!SlugRegex.IsMatch(slug))
    {
      throw new ArgumentException("Tenant slug is invalid.", nameof(slug));
    }

    return new Tenant { Name = name.Trim(), Slug = slug.ToLowerInvariant() };
  }

  public void Suspend()
  {
    if (Status == TenantStatus.Suspended) return;
    Status = TenantStatus.Suspended;
    UpdatedAt = DateTimeOffset.UtcNow;
  }

  public void Reactivate()
  {
    if (Status == TenantStatus.Active) return;
    Status = TenantStatus.Active;
    UpdatedAt = DateTimeOffset.UtcNow;
  }
}

public enum TenantStatus
{
  Active,
  Suspended,
}
