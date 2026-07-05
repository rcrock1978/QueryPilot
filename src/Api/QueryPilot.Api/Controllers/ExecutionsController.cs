using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QueryPilot.Api.Auth;
using QueryPilot.Api.Controllers;
using QueryPilot.Application.Queries;

namespace QueryPilot.Api.Controllers;

[ApiController]
[Route("v1/queries/{id:guid}")]
[Authorize]
public sealed class ExecutionsController(
  IExecutionService service,
  ITenantContextProvider tenant) : ControllerBase
{
  [HttpPost("execute")]
  [Authorize(Policy = PolicyNames.CanExecuteQuery)]
  public async Task<IActionResult> Execute(
    Guid id,
    [FromBody] ExecuteRequest? body,
    CancellationToken ct = default)
  {
    var tenantId = tenant.TenantId!.Value;
    var userId = tenant.UserId ?? throw new InvalidOperationException("Missing user id.");
    var corr = Guid.TryParse(tenant.CorrelationId, out var c) ? c : Guid.NewGuid();

    var outcome = await service.ExecuteAsync(
      tenantId, userId, id, body?.parameters, corr, ct).ConfigureAwait(false);

    if (!outcome.Success || outcome.Result is null)
    {
      return outcome.ErrorCode switch
      {
        "not_found" => NotFound(),
        "conflict" => Conflict(new { code = outcome.ErrorCode, message = outcome.ErrorMessage }),
        "policy_violation" => UnprocessableEntity(new { code = outcome.ErrorCode, message = outcome.ErrorMessage }),
        _ => StatusCode(502, new { code = outcome.ErrorCode, message = outcome.ErrorMessage }),
      };
    }
    return Ok(MapToResponse(outcome.Result));
  }

  private static object MapToResponse(ExecutionResult r) => new
  {
    execution_id = r.ExecutionId,
    columns = r.Columns.Select(c => new { name = c.Name, type = c.Type }),
    rows = r.Rows,
    row_count = r.RowCount,
    duration_ms = r.DurationMs,
  };

  public sealed record ExecuteRequest(System.Collections.Generic.IReadOnlyDictionary<string, object>? parameters);
}
