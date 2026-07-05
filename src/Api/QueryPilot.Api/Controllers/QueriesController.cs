using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using QueryPilot.Api.Auth;
using QueryPilot.Api.Gateways;
using QueryPilot.Application.Queries;

namespace QueryPilot.Api.Controllers;

[ApiController]
[Route("v1/queries")]
[Authorize]
public sealed class QueriesController(
  IQueryRequestService service,
  ITenantContextProvider tenant,
  ILogger<QueriesController> logger) : ControllerBase
{
  [HttpPost]
  [Authorize(Policy = PolicyNames.CanSubmitQuery)]
  public async Task<IActionResult> Submit(
    [FromBody] CreateQueryRequest body,
    CancellationToken ct = default)
  {
    var tenantId = tenant.TenantId!.Value;
    var userId = tenant.UserId ?? throw new InvalidOperationException("Missing user id.");
    var role = tenant.Role;

    var outcome = await service.SubmitAsync(
      tenantId,
      userId,
      body.datasource_id,
      body.question,
      body.conversation_id,
      Guid.TryParse(tenant.CorrelationId, out var corr) ? corr : Guid.NewGuid(),
      role,
      ct).ConfigureAwait(false);

    return outcome.Success
      ? Ok(MapToResponse(outcome.Snapshot!))
      : Ok(new
      {
        id = outcome.Snapshot?.Id,
        status = "failed",
        error = new { code = outcome.ErrorCode, message = outcome.ErrorMessage },
      });
  }

  [HttpPost("{id:guid}/clarify")]
  public async Task<IActionResult> Clarify(
    Guid id,
    [FromBody] ClarifyRequest body,
    CancellationToken ct = default)
  {
    var tenantId = tenant.TenantId!.Value;
    var userId = tenant.UserId ?? throw new InvalidOperationException("Missing user id.");

    var outcome = await service.ClarifyAsync(
      tenantId,
      userId,
      body.disambiguation_id,
      body.selected_option_key,
      Guid.TryParse(tenant.CorrelationId, out var corr) ? corr : Guid.NewGuid(),
      tenant.Role,
      ct).ConfigureAwait(false);

    return outcome.Success
      ? Ok(MapToResponse(outcome.Snapshot!))
      : Ok(new { status = "failed", error = new { code = outcome.ErrorCode, message = outcome.ErrorMessage } });
  }

  [HttpGet("{id:guid}")]
  public async Task<IActionResult> Get(Guid id, CancellationToken ct = default)
  {
    var snapshot = await service.GetAsync(tenant.TenantId!.Value, id, ct).ConfigureAwait(false);
    return snapshot is null ? NotFound() : Ok(MapToResponse(snapshot));
  }

  private static object MapToResponse(QueryRequestSnapshot s) => new
  {
    id = s.Id,
    status = s.Status.ToString().ToLowerInvariant(),
    generated_query = s.Generated is null ? null : new
    {
      id = s.Generated.Id,
      sql_text = s.Generated.SqlText,
      explanation = s.Generated.Explanation,
      confidence = (double)s.Generated.Confidence,
      grounding_citations = s.Generated.GroundingCitations,
      validation_status = s.Generated.ValidationStatus.ToString().ToLowerInvariant(),
    },
    disambiguation = s.Disambiguation is null ? null : new
    {
      id = s.Disambiguation.Id,
      question = s.Disambiguation.Question,
      options = s.Disambiguation.Options,
      candidate_interpretations = s.Disambiguation.CandidateInterpretations,
    },
    error = s.ErrorCode is null ? null : new { code = s.ErrorCode, message = s.ErrorMessage },
  };

  public sealed record CreateQueryRequest(Guid datasource_id, string question, Guid? conversation_id);
  public sealed record ClarifyRequest(Guid disambiguation_id, string selected_option_key);
}
