using System;

namespace QueryPilot.Domain.Tenants;

public sealed class User
{
  public Guid Id { get; private set; } = Guid.NewGuid();
  public string ExternalSubject { get; private set; } = string.Empty;
  public string Email { get; private set; } = string.Empty;
  public string? DisplayName { get; private set; }
  public DateTimeOffset CreatedAt { get; private set; } = DateTimeOffset.UtcNow;

  private User() { }

  public static User Create(string externalSubject, string email, string? displayName = null)
  {
    if (string.IsNullOrWhiteSpace(externalSubject))
    {
      throw new ArgumentException("External subject is required.", nameof(externalSubject));
    }
    if (string.IsNullOrWhiteSpace(email))
    {
      throw new ArgumentException("Email is required.", nameof(email));
    }
    return new User
    {
      ExternalSubject = externalSubject.Trim(),
      Email = email.Trim().ToLowerInvariant(),
      DisplayName = displayName?.Trim(),
    };
  }
}

public sealed class UserTenantMembership
{
  public Guid TenantId { get; private set; }
  public Guid UserId { get; private set; }
  public MembershipRole Role { get; private set; }
  public MembershipStatus Status { get; private set; } = MembershipStatus.Invited;
  public DateTimeOffset CreatedAt { get; private set; } = DateTimeOffset.UtcNow;

  private UserTenantMembership() { }

  public static UserTenantMembership Create(Guid tenantId, Guid userId, MembershipRole role)
  {
    if (tenantId == Guid.Empty) throw new ArgumentException("tenantId required.", nameof(tenantId));
    if (userId == Guid.Empty) throw new ArgumentException("userId required.", nameof(userId));
    return new UserTenantMembership
    {
      TenantId = tenantId,
      UserId = userId,
      Role = role,
    };
  }

  public void Activate() => Status = MembershipStatus.Active;
  public void Disable() => Status = MembershipStatus.Disabled;
  public void ChangeRole(MembershipRole role) => Role = role;
}

public enum MembershipRole
{
  Reader,
  Analyst,
  Author,
  Admin,
  TenantOwner,
}

public enum MembershipStatus
{
  Active,
  Invited,
  Disabled,
}
