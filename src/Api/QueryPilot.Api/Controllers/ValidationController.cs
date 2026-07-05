using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QueryPilot.Api.Auth;
using QueryPilot.Api.Controllers;
using QueryPilot.Application.Validation;

namespace QueryPilot.Api.Controllers;

[ApiController]
[Route("v1/queries/{id:guid}")]
[Authorize]
public sealed class ValidationController(
  IValidationService service,
  ITenantContextProvider tenant) : ControllerBase
{
  [HttpPost("validate")]
  [Authorize(Policy = PolicyNames.CanValidateQuery)]
  public async Task<IActionResult> Validate(Guid id, CancellationToken ct = default)
  {
    var outcome = await service.ValidateAsync(
      tenant.TenantId!.Value,
      tenant.UserId ?? throw new System.InvalidOperationException("Missing user id."),
      id,
      ct).ConfigureAwait(false);

    if (!outcome.Success && outcome.ErrorCode == "not_found")
    {
      return NotFound();
    }
    return Ok(new
    {
      validation_status = outcome.Status,
      validation_reasons = outcome.Reasons,
      estimated_row_count = outcome.EstimatedRowCount,
      estimated_cost_usd = outcome.EstimatedCostUsd,
      dry_run_explain_plan = outcome.DryRunExplainPlan,
    });
  }
}
