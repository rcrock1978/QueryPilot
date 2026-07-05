using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QueryPilot.Api.Auth;
using QueryPilot.Api.Controllers;
using QueryPilot.Application.SavedQueries;
using QueryPilot.Domain.AuditLog;
using QueryPilot.Domain.SavedQueries;
using QueryPilot.Infrastructure.Persistence;

namespace QueryPilot.Api.Controllers;

[ApiController]
[Route("v1/saved-queries")]
[Authorize]
public sealed class SavedQueriesController(
  ISavedQueryService service,
  ITenantContextProvider tenant) : ControllerBase
{
  [HttpGet]
  public async Task<IActionResult> List(
    [FromQuery] Guid? datasource_id,
    [FromQuery] string? tag,
    [FromQuery] string? q,
    [FromQuery] int limit = 50,
    CancellationToken ct = default)
  {
    var items = await service.ListAsync(
      tenant.TenantId!.Value, datasource_id, tag, q, limit, ct).ConfigureAwait(false);
    return Ok(new { items, has_more = items.Count == limit });
  }

  [HttpPost]
  [Authorize(Policy = PolicyNames.CanManageSavedQueries)]
  public async Task<IActionResult> Create([FromBody] CreateSavedQuery body, CancellationToken ct = default)
  {
    var tenantId = tenant.TenantId!.Value;
    var userId = tenant.UserId ?? throw new InvalidOperationException("Missing user id.");
    var corr = Guid.TryParse(tenant.CorrelationId, out var c) ? c : Guid.NewGuid();
    var sq = await service.PublishAsync(
      tenantId, userId, body.name, body.description, body.datasource_id,
      body.sql_text, body.parameters ?? new List<QueryParameter>(), body.tags, corr, ct).ConfigureAwait(false);
    return CreatedAtAction(nameof(Get), new { id = sq.Id }, sq);
  }

  [HttpGet("{id:guid}")]
  public async Task<IActionResult> Get(Guid id, CancellationToken ct = default)
  {
    var detail = await service.GetAsync(tenant.TenantId!.Value, id, ct).ConfigureAwait(false);
    return detail is null ? NotFound() : Ok(detail);
  }

  [HttpPost("{id:guid}/revisions")]
  [Authorize(Policy = PolicyNames.CanManageSavedQueries)]
  public async Task<IActionResult> AddRevision(
    Guid id,
    [FromBody] CreateRevision body,
    CancellationToken ct = default)
  {
    var tenantId = tenant.TenantId!.Value;
    var userId = tenant.UserId ?? throw new InvalidOperationException("Missing user id.");
    var corr = Guid.TryParse(tenant.CorrelationId, out var c) ? c : Guid.NewGuid();
    var rev = await service.AddRevisionAsync(
      tenantId, userId, id, body.sql_text, body.parameters ?? new List<QueryParameter>(),
      body.change_note, corr, ct).ConfigureAwait(false);
    return Created($"/v1/saved-queries/{id}/revisions/{rev.Id}", rev);
  }

  public sealed record CreateSavedQuery(
    string name,
    string? description,
    Guid datasource_id,
    string sql_text,
    List<QueryParameter>? parameters,
    List<string>? tags);

  public sealed record CreateRevision(
    string sql_text,
    List<QueryParameter>? parameters,
    string? change_note);
}
