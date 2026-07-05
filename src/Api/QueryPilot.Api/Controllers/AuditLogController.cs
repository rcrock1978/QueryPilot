using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QueryPilot.Api.Auth;
using QueryPilot.Api.Controllers;
using QueryPilot.Infrastructure.Persistence;

namespace QueryPilot.Api.Controllers;

[ApiController]
[Route("v1/audit-log")]
[Authorize(Policy = PolicyNames.CanReadAuditLog)]
public sealed class AuditLogController(
  QueryPilotDbContext db,
  ITenantContextProvider tenant) : ControllerBase
{
  [HttpGet]
  public async Task<IActionResult> List(
    [FromQuery] string? cursor,
    [FromQuery] int limit = 50,
    [FromQuery] string? action = null,
    [FromQuery] string? resource_type = null,
    [FromQuery] DateTimeOffset? from = null,
    [FromQuery] DateTimeOffset? to = null,
    CancellationToken ct = default)
  {
    var tenantId = tenant.TenantId!.Value;
    var query = db.AuditLog.AsNoTracking().Where(e => e.TenantId == tenantId);
    if (!string.IsNullOrEmpty(action)) query = query.Where(e => e.Action == action);
    if (!string.IsNullOrEmpty(resource_type)) query = query.Where(e => e.ResourceType == resource_type);
    if (from.HasValue) query = query.Where(e => e.CreatedAt >= from.Value);
    if (to.HasValue) query = query.Where(e => e.CreatedAt <= to.Value);

    var items = await query
      .OrderByDescending(e => e.CreatedAt)
      .Take(Math.Clamp(limit, 1, 200))
      .ToListAsync(ct)
      .ConfigureAwait(false);
    return Ok(new { items, has_more = items.Count == limit });
  }
}
