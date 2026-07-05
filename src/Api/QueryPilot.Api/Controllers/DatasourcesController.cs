using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QueryPilot.Api.Auth;
using QueryPilot.Api.Gateways;
using QueryPilot.Application.Queries;
using QueryPilot.Domain.Datasources;
using QueryPilot.Infrastructure.Persistence;
using QueryPilot.Infrastructure.Vault;

namespace QueryPilot.Api.Controllers;

[ApiController]
[Route("v1/datasources")]
[Authorize]
public sealed class DatasourcesController(
  QueryPilotDbContext db,
  IVaultClient vault,
  ITenantContextProvider tenantContext,
  ILogger<DatasourcesController> logger) : ControllerBase
{
  [HttpGet]
  [Authorize(Policy = PolicyNames.CanReadDatasources)]
  public async Task<IActionResult> List(
    [FromQuery] string? cursor,
    [FromQuery] int limit = 50,
    [FromQuery] string? status = null,
    [FromQuery] string? engine = null,
    [FromQuery] string? q = null,
    CancellationToken ct = default)
  {
    var tenant = tenantContext.TenantId!.Value;

    var query = db.Datasources
      .AsNoTracking()
      .Where(d => d.TenantId == tenant);

    if (!string.IsNullOrEmpty(status) && Enum.TryParse<DatasourceStatus>(status, true, out var s))
    {
      query = query.Where(d => d.Status == s);
    }
    if (!string.IsNullOrEmpty(engine) && Enum.TryParse<DatasourceEngine>(engine, true, out var e))
    {
      query = query.Where(d => d.Engine == e);
    }
    if (!string.IsNullOrEmpty(q))
    {
      var needle = q.Trim();
      query = query.Where(d => d.Name.Contains(needle));
    }

    query = query.OrderByDescending(d => d.CreatedAt);
    var items = await query.Take(Math.Clamp(limit, 1, 200)).ToListAsync(ct).ConfigureAwait(false);
    return Ok(new { items = items, has_more = items.Count == limit });
  }

  [HttpPost]
  [Authorize(Policy = PolicyNames.CanRegisterDatasource)]
  public async Task<IActionResult> Create(
    [FromBody] CreateDatasourceRequest body,
    CancellationToken ct = default)
  {
    var tenant = tenantContext.TenantId!.Value;
    if (!Enum.TryParse<DatasourceEngine>(body.engine, true, out var engine))
    {
      return Problem(statusCode: 422, title: "validation", detail: $"Unknown engine {body.engine}.");
    }

    var secretName = $"ds-{Guid.NewGuid():N}";
    var secretValue = $"Host={body.host};Port={body.port};Database={body.database_name};" +
      $"Username={body.credentials.user};Password={body.credentials.password};SslMode=Require";
    var credentialRef = await vault.SetSecretAsync(
      vaultUri: $"https://querypilot-{tenantContext.CorrelationId}.vault.azure.net/secrets/",
      secretName: secretName,
      value: secretValue,
      ct).ConfigureAwait(false);

    var ds = Datasource.Create(
      tenant,
      body.name,
      engine,
      credentialRef,
      body.host,
      body.port,
      body.database_name);
    db.Datasources.Add(ds);
    await db.SaveChangesAsync(ct).ConfigureAwait(false);

    return CreatedAtAction(nameof(Get), new { id = ds.Id }, ds);
  }

  [HttpGet("{id:guid}")]
  [Authorize(Policy = PolicyNames.CanReadDatasources)]
  public async Task<IActionResult> Get(Guid id, CancellationToken ct = default)
  {
    var tenant = tenantContext.TenantId!.Value;
    var ds = await db.Datasources
      .AsNoTracking()
      .FirstOrDefaultAsync(d => d.Id == id && d.TenantId == tenant, ct)
      .ConfigureAwait(false);
    return ds is null ? NotFound() : Ok(ds);
  }

  [HttpDelete("{id:guid}")]
  [Authorize(Policy = PolicyNames.CanRegisterDatasource)]
  public async Task<IActionResult> Delete(Guid id, CancellationToken ct = default)
  {
    var tenant = tenantContext.TenantId!.Value;
    var ds = await db.Datasources
      .FirstOrDefaultAsync(d => d.Id == id && d.TenantId == tenant, ct)
      .ConfigureAwait(false);
    if (ds is null) return NotFound();
    ds.Disable();
    await db.SaveChangesAsync(ct).ConfigureAwait(false);
    return NoContent();
  }

  public sealed record CreateDatasourceRequest(
    string name,
    string engine,
    string? host,
    int? port,
    string? database_name,
    Credentials credentials);

  public sealed record Credentials(string user, string password);
}
