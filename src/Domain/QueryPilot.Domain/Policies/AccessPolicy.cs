using System;
using System.Collections.Generic;
using System.Linq;

namespace QueryPilot.Domain.Policies;

/// <summary>
/// Row- and column-level access policy. Multiple policies can apply to
/// the same (datasource, subject); they are merged by the QES wrapper
/// builder, sorted by priority desc. See data-model.md §AccessPolicy.
/// </summary>
public sealed class AccessPolicy
{
  public Guid Id { get; private set; } = Guid.NewGuid();
  public Guid TenantId { get; private set; }
  public Guid DatasourceId { get; private set; }
  public string? SubjectRole { get; private set; }
  public string? RowPredicate { get; private set; }
  public IReadOnlyList<string>? ColumnAllowlist { get; private set; }
  public IReadOnlyList<string>? ColumnDenylist { get; private set; }
  public int Priority { get; private set; }
  public bool Enabled { get; private set; } = true;
  public DateTimeOffset CreatedAt { get; private set; } = DateTimeOffset.UtcNow;
  public DateTimeOffset UpdatedAt { get; private set; } = DateTimeOffset.UtcNow;

  private AccessPolicy() { }

  public static AccessPolicy Create(
    Guid tenantId,
    Guid datasourceId,
    string? subjectRole,
    string? rowPredicate,
    IReadOnlyList<string>? columnAllowlist,
    IReadOnlyList<string>? columnDenylist,
    int priority)
  {
    if (tenantId == Guid.Empty) throw new ArgumentException("tenantId required.", nameof(tenantId));
    if (datasourceId == Guid.Empty) throw new ArgumentException("datasourceId required.", nameof(datasourceId));
    if (columnAllowlist is not null && columnDenylist is not null
        && columnAllowlist.Intersect(columnDenylist).Any())
    {
      throw new ArgumentException(
        "A column may not appear in both allowlist and denylist.",
        nameof(columnAllowlist));
    }

    return new AccessPolicy
    {
      TenantId = tenantId,
      DatasourceId = datasourceId,
      SubjectRole = subjectRole,
      RowPredicate = rowPredicate,
      ColumnAllowlist = columnAllowlist,
      ColumnDenylist = columnDenylist,
      Priority = priority,
    };
  }

  public void Update(
    string? rowPredicate,
    IReadOnlyList<string>? columnAllowlist,
    IReadOnlyList<string>? columnDenylist,
    int priority,
    bool enabled)
  {
    if (columnAllowlist is not null && columnDenylist is not null
        && columnAllowlist.Intersect(columnDenylist).Any())
    {
      throw new ArgumentException(
        "A column may not appear in both allowlist and denylist.",
        nameof(columnAllowlist));
    }

    RowPredicate = rowPredicate;
    ColumnAllowlist = columnAllowlist;
    ColumnDenylist = columnDenylist;
    Priority = priority;
    Enabled = enabled;
    UpdatedAt = DateTimeOffset.UtcNow;
  }
}
