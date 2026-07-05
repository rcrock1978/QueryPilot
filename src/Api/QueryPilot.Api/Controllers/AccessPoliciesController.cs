using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QueryPilot.Api.Auth;
using QueryPilot.Api.Controllers;
using QueryPilot.Domain.AuditLog;
using QueryPilot.Domain.Policies;
using QueryPilot.Infrastructure.Persistence;

namespace QueryPilot.Api.Controllers;

[ApiController]
[Route("v1/access-policies")]
[Authorize]
public sealed class AccessPoliciesController(
  QueryPilotDbContext db,
  ITenantContextProvider tenant,
  IAuditLogWriter audit) : ControllerBase
{
  [HttpGet]
  public async Task<IActionResult> List([FromQuery] Guid datasource_id, CancellationToken ct = default)
  {
    var tenantId = tenant.TenantId!.Value;
    var items = await db.AccessPolicies
      .AsNoTracking()
      .Where(p => p.TenantId == tenantId && p.DatasourceId == datasource_id)
      .OrderByDescending(p => p.Priority)
      .ToListAsync(ct).ConfigureAwait(false);
    return Ok(items);
  }

  [HttpPost]
  [Authorize(Policy = PolicyNames.CanManagePolicies)]
  public async Task<IActionResult> Create([FromBody] CreatePolicyRequest body, CancellationToken ct = default)
  {
    var tenantId = tenant.TenantId!.Value;
    var userId = tenant.UserId ?? throw new InvalidOperationException("Missing user id.");
    var policy = AccessPolicy.Create(
      tenantId,
      body.datasource_id,
      body.subject_role,
      body.row_predicate,
      body.column_allowlist,
      body.column_denylist,
      body.priority);
    db.AccessPolicies.Add(policy);
    await db.SaveChangesAsync(ct).ConfigureAwait(false);

    await audit.WriteAsync(AuditLogEntry.Create(
      tenantId, "policy.created", AuditOutcome.Success,
      actorUserId: userId,
      resourceType: "access_policy", resourceId: policy.Id,
      details: System.Text.Json.JsonSerializer.SerializeToDocument(new
      {
        datasource_id = policy.DatasourceId,
        priority = policy.Priority,
        subject_role = policy.SubjectRole,
      }),
      correlationId: null), ct).ConfigureAwait(false);

    return CreatedAtAction(nameof(List), new { datasource_id = body.datasource_id }, policy);
  }

  [HttpPatch("{id:guid}")]
  [Authorize(Policy = PolicyNames.CanManagePolicies)]
  public async Task<IActionResult> Update(Guid id, [FromBody] UpdatePolicyRequest body, CancellationToken ct = default)
  {
    var tenantId = tenant.TenantId!.Value;
    var userId = tenant.UserId ?? throw new InvalidOperationException("Missing user id.");
    var policy = await db.AccessPolicies
      .FirstOrDefaultAsync(p => p.Id == id && p.TenantId == tenantId, ct).ConfigureAwait(false);
    if (policy is null) return NotFound();
    policy.Update(body.row_predicate, body.column_allowlist, body.column_denylist, body.priority, body.enabled);
    await db.SaveChangesAsync(ct).ConfigureAwait(false);

    await audit.WriteAsync(AuditLogEntry.Create(
      tenantId, "policy.updated", AuditOutcome.Success,
      actorUserId: userId,
      resourceType: "access_policy", resourceId: policy.Id,
      details: System.Text.Json.JsonSerializer.SerializeToDocument(new { priority = policy.Priority, enabled = policy.Enabled }),
      correlationId: null), ct).ConfigureAwait(false);

    return Ok(policy);
  }

  [HttpDelete("{id:guid}")]
  [Authorize(Policy = PolicyNames.CanManagePolicies)]
  public async Task<IActionResult> Delete(Guid id, CancellationToken ct = default)
  {
    var tenantId = tenant.TenantId!.Value;
    var userId = tenant.UserId ?? throw new InvalidOperationException("Missing user id.");
    var policy = await db.AccessPolicies
      .FirstOrDefaultAsync(p => p.Id == id && p.TenantId == tenantId, ct).ConfigureAwait(false);
    if (policy is null) return NotFound();
    db.AccessPolicies.Remove(policy);
    await db.SaveChangesAsync(ct).ConfigureAwait(false);

    await audit.WriteAsync(AuditLogEntry.Create(
      tenantId, "policy.deleted", AuditOutcome.Success,
      actorUserId: userId,
      resourceType: "access_policy", resourceId: id,
      details: System.Text.Json.JsonSerializer.SerializeToDocument(new { }),
      correlationId: null), ct).ConfigureAwait(false);

    return NoContent();
  }

  public sealed record CreatePolicyRequest(
    Guid datasource_id,
    string? subject_role,
    string? row_predicate,
    IReadOnlyList<string>? column_allowlist,
    IReadOnlyList<string>? column_denylist,
    int priority);

  public sealed record UpdatePolicyRequest(
    string? row_predicate,
    IReadOnlyList<string>? column_allowlist,
    IReadOnlyList<string>? column_denylist,
    int priority,
    bool enabled);
}
