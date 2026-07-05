using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QueryPilot.Api.Auth;
using QueryPilot.Api.Controllers;
using QueryPilot.Domain.Tenants;
using QueryPilot.Infrastructure.Persistence;

namespace QueryPilot.Api.Controllers;

[ApiController]
[Route("v1/tenants")]
[Authorize]
public sealed class TenantsController(
  QueryPilotDbContext db,
  ITenantContextProvider tenant,
  ILogger<TenantsController> logger) : ControllerBase
{
  [HttpPost]
  [Authorize(Policy = PolicyNames.IsTenantOwner)]
  public async Task<IActionResult> Create([FromBody] CreateTenant body, CancellationToken ct = default)
  {
    var t = Tenant.Create(body.name, body.slug);
    db.Tenants.Add(t);
    await db.SaveChangesAsync(ct).ConfigureAwait(false);
    return CreatedAtAction(nameof(Get), new { id = t.Id }, t);
  }

  [HttpGet("{id:guid}")]
  public async Task<IActionResult> Get(Guid id, CancellationToken ct = default)
  {
    var t = await db.Tenants.AsNoTracking()
      .FirstOrDefaultAsync(x => x.Id == id, ct)
      .ConfigureAwait(false);
    return t is null ? NotFound() : Ok(t);
  }

  [HttpPost("{id:guid}/members")]
  [Authorize(Policy = PolicyNames.IsTenantOwner)]
  public async Task<IActionResult> Invite(
    Guid id,
    [FromBody] InviteMember body,
    CancellationToken ct = default)
  {
    // In v1 the membership is created with status=Invited; an out-of-band
    // email is sent by a separate worker. The API persists the row.
    var user = User.Create(body.email, body.email);
    db.Users.Add(user);
    var role = Enum.Parse<MembershipRole>(body.role, true);
    db.Memberships.Add(UserTenantMembership.Create(id, user.Id, role));
    await db.SaveChangesAsync(ct).ConfigureAwait(false);
    return Created($"/v1/tenants/{id}/members/{user.Id}", new { user_id = user.Id });
  }

  [HttpPatch("{id:guid}/members/{userId:guid}")]
  [Authorize(Policy = PolicyNames.IsTenantOwner)]
  public async Task<IActionResult> ChangeRole(
    Guid id,
    Guid userId,
    [FromBody] ChangeRole body,
    CancellationToken ct = default)
  {
    var m = await db.Memberships
      .FirstOrDefaultAsync(x => x.TenantId == id && x.UserId == userId, ct)
      .ConfigureAwait(false);
    if (m is null) return NotFound();
    m.ChangeRole(Enum.Parse<MembershipRole>(body.role, true));
    await db.SaveChangesAsync(ct).ConfigureAwait(false);
    return NoContent();
  }

  public sealed record CreateTenant(string name, string slug);
  public sealed record InviteMember(string email, string role);
  public sealed record ChangeRole(string role);
}
