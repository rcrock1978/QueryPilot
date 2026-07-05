using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Grpc.Core;
using Microsoft.Extensions.Logging;
using QueryPilot.Agent.V1;
using static QueryPilot.Agent.V1.Agent;

namespace QueryPilot.Api.Gateways;

/// <summary>
/// .NET adapter for the Python agent service (gRPC). The gateway enforces
/// per-call timeouts and surfaces stable error codes; the agent runtime
/// enforces the tool allowlist. See
/// specs/001-nl2sql-copilot/contracts/agent.md.
/// </summary>
public interface IAgentGateway
{
  Task<AgentGenerateResult> GenerateAsync(AgentGenerateRequest request, CancellationToken ct = default);
}

public sealed record AgentGenerateRequest(
  Guid TenantId,
  Guid UserId,
  Guid DatasourceId,
  string Question,
  Guid? ConversationId,
  Guid CorrelationId,
  string Role,
  string IdempotencyKey,
  IReadOnlyList<(string DisambiguationId, string SelectedOptionKey)> PriorClarifications);

public sealed record AgentGenerateResult(
  AgentResultKind Kind,
  string? SqlText,
  string? Explanation,
  double? Confidence,
  IReadOnlyList<AgentCitation>? Citations,
  string? ClarificationQuestion,
  IReadOnlyList<AgentOption>? ClarificationOptions,
  IReadOnlyList<AgentInterpretation>? CandidateInterpretations,
  string? FailureCode,
  string? FailureMessage,
  string ValidationStatus);

public enum AgentResultKind { Generated, Clarifying, Failed }

public sealed record AgentCitation(string Table, string Column, string? RowId);
public sealed record AgentOption(string Key, string Label, string Rationale);
public sealed record AgentInterpretation(string Key, string SqlPreview, double Confidence);

public sealed class AgentGateway(
  AgentClient client,
  ILogger<AgentGateway> logger) : IAgentGateway
{
  public async Task<AgentGenerateResult> GenerateAsync(AgentGenerateRequest request, CancellationToken ct = default)
  {
    ArgumentNullException.ThrowIfNull(request);

    var grpcRequest = new GenerateRequest
    {
      TenantId = request.TenantId.ToString(),
      UserId = request.UserId.ToString(),
      DatasourceId = request.DatasourceId.ToString(),
      Question = request.Question,
      ConversationId = request.ConversationId?.ToString() ?? string.Empty,
      IdempotencyKey = request.IdempotencyKey,
      CorrelationId = request.CorrelationId.ToString(),
    };
    foreach (var prior in request.PriorClarifications)
    {
      grpcRequest.PriorClarifications.Add(new ClarificationAnswer
      {
        DisambiguationId = prior.DisambiguationId,
        SelectedOptionKey = prior.SelectedOptionKey,
      });
    }

    try
    {
      var response = await client.GenerateAsync(grpcRequest, cancellationToken: ct).ConfigureAwait(false);
      return Map(response);
    }
    catch (RpcException ex) when (ex.StatusCode == StatusCode.DeadlineExceeded)
    {
      logger.LogWarning(ex, "Agent generate call exceeded deadline for tenant {TenantId}", request.TenantId);
      return new AgentGenerateResult(
        AgentResultKind.Failed, null, null, null, null, null, null, null,
        FailureCode: "llm_timeout",
        FailureMessage: "Model did not respond in time.",
        ValidationStatus: string.Empty);
    }
    catch (RpcException ex)
    {
      logger.LogWarning(ex, "Agent generate call failed for tenant {TenantId}", request.TenantId);
      return new AgentGenerateResult(
        AgentResultKind.Failed, null, null, null, null, null, null, null,
        FailureCode: "llm_unavailable",
        FailureMessage: ex.Status.Detail,
        ValidationStatus: string.Empty);
    }
  }

  private static AgentGenerateResult Map(GenerateResponse response) => response.ResultCase switch
  {
    GenerateResponse.ResultOneofCase.Generated => new AgentGenerateResult(
      AgentResultKind.Generated,
      SqlText: response.Generated.SqlText,
      Explanation: response.Generated.Explanation,
      Confidence: response.Generated.Confidence,
      Citations: MapCitations(response.Generated.Citations),
      ClarificationQuestion: null,
      ClarificationOptions: null,
      CandidateInterpretations: null,
      FailureCode: null,
      FailureMessage: null,
      ValidationStatus: response.Generated.ValidationStatus),

    GenerateResponse.ResultOneofCase.Clarifying => new AgentGenerateResult(
      AgentResultKind.Clarifying,
      SqlText: null,
      Explanation: null,
      Confidence: null,
      Citations: null,
      ClarificationQuestion: response.Clarifying.Question,
      ClarificationOptions: MapOptions(response.Clarifying.Options),
      CandidateInterpretations: MapInterpretations(response.Clarifying.CandidateInterpretations),
      FailureCode: null,
      FailureMessage: null,
      ValidationStatus: string.Empty),

    GenerateResponse.ResultOneofCase.Failed => new AgentGenerateResult(
      AgentResultKind.Failed,
      SqlText: null,
      Explanation: null,
      Confidence: null,
      Citations: null,
      ClarificationQuestion: null,
      ClarificationOptions: null,
      CandidateInterpretations: null,
      FailureCode: response.Failed.Code,
      FailureMessage: response.Failed.Message,
      ValidationStatus: string.Empty),

    _ => new AgentGenerateResult(
      AgentResultKind.Failed,
      null, null, null, null, null, null, null,
      FailureCode: "internal_error",
      FailureMessage: "Agent returned no result.",
      ValidationStatus: string.Empty),
  };

  private static IReadOnlyList<AgentCitation> MapCitations(
    global::Google.Protobuf.Collections.RepeatedField<Citation> citations)
  {
    var list = new List<AgentCitation>(citations.Count);
    foreach (var c in citations)
    {
      list.Add(new AgentCitation(c.Table, c.Column, string.IsNullOrEmpty(c.RowId) ? null : c.RowId));
    }
    return list;
  }

  private static IReadOnlyList<AgentOption> MapOptions(
    global::Google.Protobuf.Collections.RepeatedField<Option> options)
  {
    var list = new List<AgentOption>(options.Count);
    foreach (var o in options)
    {
      list.Add(new AgentOption(o.Key, o.Label, o.Rationale));
    }
    return list;
  }

  private static IReadOnlyList<AgentInterpretation> MapInterpretations(
    global::Google.Protobuf.Collections.RepeatedField<Interpretation> interpretations)
  {
    var list = new List<AgentInterpretation>(interpretations.Count);
    foreach (var i in interpretations)
    {
      list.Add(new AgentInterpretation(i.Key, i.SqlPreview, i.Confidence));
    }
    return list;
  }
}
