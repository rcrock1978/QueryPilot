using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using QueryPilot.Api.Gateways;
using QueryPilot.Application.AuditLog;
using QueryPilot.Domain.AuditLog;
using QueryPilot.Domain.Queries;
using QueryPilot.Infrastructure.Persistence;

namespace QueryPilot.Application.Queries;

public interface IQueryRequestService
{
  Task<QueryRequestOutcome> SubmitAsync(
    Guid tenantId,
    Guid userId,
    Guid datasourceId,
    string redactedQuestion,
    Guid? conversationId,
    Guid correlationId,
    string role,
    CancellationToken ct = default);

  Task<QueryRequestOutcome> ClarifyAsync(
    Guid tenantId,
    Guid userId,
    Guid disambiguationId,
    string selectedOptionKey,
    Guid correlationId,
    string role,
    CancellationToken ct = default);

  Task<QueryRequestSnapshot?> GetAsync(
    Guid tenantId,
    Guid queryRequestId,
    CancellationToken ct = default);
}

public sealed record QueryRequestSnapshot(
  Guid Id,
  Guid DatasourceId,
  QueryStatus Status,
  string Question,
  GeneratedQuery? Generated,
  DisambiguationPrompt? Disambiguation,
  string? ErrorCode,
  string? ErrorMessage,
  DateTimeOffset CreatedAt);

public sealed record QueryRequestOutcome(
  bool Success,
  QueryRequestSnapshot? Snapshot,
  string? ErrorCode,
  string? ErrorMessage);

public sealed class QueryRequestService(
  QueryPilotDbContext db,
  IAgentGateway agentGateway,
  IAuditLogWriter audit,
  IRedactionPipeline redaction) : IQueryRequestService
{
  public async Task<QueryRequestOutcome> SubmitAsync(
    Guid tenantId,
    Guid userId,
    Guid datasourceId,
    string redactedQuestion,
    Guid? conversationId,
    Guid correlationId,
    string role,
    CancellationToken ct = default)
  {
    if (string.IsNullOrWhiteSpace(redactedQuestion))
    {
      return new QueryRequestOutcome(false, null, "validation", "Question is required.");
    }

    var request = QueryRequest.Create(
      tenantId, userId, datasourceId, redactedQuestion,
      redactionMapId: null, conversationId: conversationId);
    db.QueryRequests.Add(request);
    await db.SaveChangesAsync(ct).ConfigureAwait(false);

    var agent = await agentGateway.GenerateAsync(
      new AgentGenerateRequest(
        tenantId, userId, datasourceId, redactedQuestion,
        conversationId, correlationId, role,
        IdempotencyKey: request.Id.ToString(),
        PriorClarifications: Array.Empty<(string, string)>()),
      ct).ConfigureAwait(false);

    return await PersistResultAsync(request, agent, ct).ConfigureAwait(false);
  }

  public async Task<QueryRequestOutcome> ClarifyAsync(
    Guid tenantId,
    Guid userId,
    Guid disambiguationId,
    string selectedOptionKey,
    Guid correlationId,
    string role,
    CancellationToken ct = default)
  {
    var dis = await db.Disambiguations
      .FirstOrDefaultAsync(d => d.Id == disambiguationId, ct)
      .ConfigureAwait(false);
    if (dis is null)
    {
      return new QueryRequestOutcome(false, null, "not_found", "Disambiguation not found.");
    }
    var request = await db.QueryRequests
      .FirstOrDefaultAsync(r => r.Id == dis.QueryRequestId, ct)
      .ConfigureAwait(false);
    if (request is null || request.TenantId != tenantId)
    {
      return new QueryRequestOutcome(false, null, "not_found", "Disambiguation not found.");
    }
    dis.Answer(selectedOptionKey);
    request.MoveToPending();
    await db.SaveChangesAsync(ct).ConfigureAwait(false);

    var agent = await agentGateway.GenerateAsync(
      new AgentGenerateRequest(
        tenantId, userId, request.DatasourceId, request.Question,
        request.ConversationId, correlationId, role,
        IdempotencyKey: request.Id.ToString(),
        PriorClarifications: new[] { (disambiguationId.ToString(), selectedOptionKey) }),
      ct).ConfigureAwait(false);

    return await PersistResultAsync(request, agent, ct).ConfigureAwait(false);
  }

  public async Task<QueryRequestSnapshot?> GetAsync(
    Guid tenantId,
    Guid queryRequestId,
    CancellationToken ct = default)
  {
    var r = await db.QueryRequests
      .Include(x => x.GeneratedQueries)
      .FirstOrDefaultAsync(x => x.Id == queryRequestId, ct)
      .ConfigureAwait(false);
    if (r is null || r.TenantId != tenantId) return null;
    return new QueryRequestSnapshot(
      r.Id, r.DatasourceId, r.Status, r.Question,
      r.GeneratedQueries.FirstOrDefault(),
      null, null, null, r.CreatedAt);
  }

  private async Task<QueryRequestOutcome> PersistResultAsync(
    QueryRequest request,
    AgentGenerateResult agent,
    CancellationToken ct)
  {
    switch (agent.Kind)
    {
      case AgentResultKind.Generated:
        {
          var citations = JsonSerializer.SerializeToDocument(
            agent.Citations ?? Array.Empty<AgentCitation>());
          var gen = GeneratedQuery.Create(
            request.Id,
            agent.SqlText ?? string.Empty,
            agent.Explanation ?? string.Empty,
            (decimal)(agent.Confidence ?? 0.0),
            citations);
          gen.SetValidation(ParseValidation(agent.ValidationStatus));
          db.GeneratedQueries.Add(gen);
          request.MoveToGenerated();
          await db.SaveChangesAsync(ct).ConfigureAwait(false);

          await audit.WriteAsync(AuditLogEntry.Create(
            request.TenantId, "query.generated", AuditOutcome.Success,
            actorUserId: request.UserId,
            resourceType: "query_request", resourceId: request.Id,
            details: JsonSerializer.SerializeToDocument(new
            {
              sql_hash = Sha256(agent.SqlText ?? string.Empty),
              confidence = agent.Confidence ?? 0.0,
              validation_status = agent.ValidationStatus,
            }),
            correlationId: Guid.TryParse(request.ConversationId?.ToString(), out var corr) ? corr : null),
            ct).ConfigureAwait(false);

          return new QueryRequestOutcome(true, Snapshot(request, gen, null, null), null, null);
        }
      case AgentResultKind.Clarifying:
        {
          var dis = DisambiguationPrompt.Create(
            request.Id,
            agent.ClarificationQuestion ?? string.Empty,
            JsonSerializer.SerializeToDocument(agent.ClarificationOptions ?? Array.Empty<AgentOption>()),
            JsonSerializer.SerializeToDocument(agent.CandidateInterpretations ?? Array.Empty<AgentInterpretation>()));
          db.Disambiguations.Add(dis);
          request.MoveToClarifying();
          await db.SaveChangesAsync(ct).ConfigureAwait(false);
          return new QueryRequestOutcome(true, Snapshot(request, null, dis, null), null, null);
        }
      case AgentResultKind.Failed:
      default:
        {
          request.MoveToFailed();
          await db.SaveChangesAsync(ct).ConfigureAwait(false);
          await audit.WriteAsync(AuditLogEntry.Create(
            request.TenantId, "query.failed", AuditOutcome.Failed,
            actorUserId: request.UserId,
            resourceType: "query_request", resourceId: request.Id,
            details: JsonSerializer.SerializeToDocument(new { code = agent.FailureCode }),
            correlationId: null),
            ct).ConfigureAwait(false);
          return new QueryRequestOutcome(false, Snapshot(request, null, null, agent.FailureCode, agent.FailureMessage),
            agent.FailureCode, agent.FailureMessage);
        }
    }
  }

  private static QueryRequestSnapshot Snapshot(
    QueryRequest request,
    GeneratedQuery? generated,
    DisambiguationPrompt? disambiguation,
    string? errorCode = null,
    string? errorMessage = null) => new(
    request.Id, request.DatasourceId, request.Status, request.Question,
    generated, disambiguation, errorCode, errorMessage, request.CreatedAt);

  private static ValidationStatus ParseValidation(string raw) => raw switch
  {
    "passed" => ValidationStatus.Passed,
    "failed" => ValidationStatus.Failed,
    _ => ValidationStatus.Skipped,
  };

  private static string Sha256(string s)
  {
    using var sha = System.Security.Cryptography.SHA256.Create();
    var bytes = sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(s));
    return "sha256:" + Convert.ToHexString(bytes).ToLowerInvariant();
  }
}

/// <summary>
/// Reversible PII pipeline. The gateway runs this on every inbound
/// question; the agent never sees the raw values.
/// </summary>
public interface IRedactionPipeline
{
  Task<(string redacted, Guid? mapId)> RedactAsync(
    Guid tenantId,
    Guid userId,
    string text,
    CancellationToken ct = default);
}
