using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using QueryPilot.Domain.Policies;
using QueryPilot.Infrastructure.Persistence;

namespace QueryPilot.Application.Policies;

/// <summary>
/// Resolves the active access policies for a (subject, action, resource)
/// tuple. Multiple policies can apply; they are merged deterministically
/// (sorted by priority desc) so the QES wrapper builder has a single,
/// consistent view. See specs/001-nl2sql-copilot/data-model.md §AccessPolicy.
/// </summary>
public interface IPolicyResolver
{
  Task<IReadOnlyList<AccessPolicy>> ResolveAsync(
    Guid tenantId,
    Guid datasourceId,
    string subjectRole,
    CancellationToken ct = default);
}

public sealed class PolicyResolver(QueryPilotDbContext db) : IPolicyResolver
{
  public async Task<IReadOnlyList<AccessPolicy>> ResolveAsync(
    Guid tenantId,
    Guid datasourceId,
    string subjectRole,
    CancellationToken ct = default)
  {
    ArgumentNullException.ThrowIfNull(subjectRole);

    var policies = await db.AccessPolicies
      .AsNoTracking()
      .Where(p =>
        p.TenantId == tenantId
        && p.DatasourceId == datasourceId
        && p.Enabled
        && (p.SubjectRole == null || p.SubjectRole == subjectRole))
      .OrderByDescending(p => p.Priority)
      .ToListAsync(ct)
      .ConfigureAwait(false);

    return policies;
  }
}
