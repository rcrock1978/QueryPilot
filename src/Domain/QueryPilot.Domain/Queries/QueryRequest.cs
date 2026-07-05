using System;
using System.Collections.Generic;
using System.Text.Json;
using QueryPilot.Domain.Tenants;

namespace QueryPilot.Domain.Queries;

public sealed class QueryRequest
{
  public Guid Id { get; private set; } = Guid.NewGuid();
  public Guid TenantId { get; private set; }
  public Guid UserId { get; private set; }
  public Guid DatasourceId { get; private set; }
  public string Question { get; private set; } = string.Empty;
  public Guid? RedactionMapId { get; private set; }
  public Guid? ConversationId { get; private set; }
  public QueryStatus Status { get; private set; } = QueryStatus.Pending;
  public DateTimeOffset CreatedAt { get; private set; } = DateTimeOffset.UtcNow;

  private QueryRequest() { }

  public static QueryRequest Create(
    Guid tenantId,
    Guid userId,
    Guid datasourceId,
    string redactedQuestion,
    Guid? redactionMapId = null,
    Guid? conversationId = null)
  {
    if (tenantId == Guid.Empty) throw new ArgumentException("tenantId required.", nameof(tenantId));
    if (userId == Guid.Empty) throw new ArgumentException("userId required.", nameof(userId));
    if (datasourceId == Guid.Empty) throw new ArgumentException("datasourceId required.", nameof(datasourceId));
    if (string.IsNullOrWhiteSpace(redactedQuestion))
    {
      throw new ArgumentException("question required.", nameof(redactedQuestion));
    }
    return new QueryRequest
    {
      TenantId = tenantId,
      UserId = userId,
      DatasourceId = datasourceId,
      Question = redactedQuestion,
      RedactionMapId = redactionMapId,
      ConversationId = conversationId,
    };
  }

  public void MoveToClarifying() => Transition(QueryStatus.Pending, QueryStatus.Clarifying);
  public void MoveToPending() => Transition(QueryStatus.Clarifying, QueryStatus.Pending);
  public void MoveToGenerated() => Transition(QueryStatus.Pending, QueryStatus.Generated);
  public void MoveToFailed()
  {
    if (Status is QueryStatus.Generated or QueryStatus.Executed) return;
    Status = QueryStatus.Failed;
  }
  public void MoveToExecuted() => Transition(QueryStatus.Generated, QueryStatus.Executed);

  private void Transition(QueryStatus from, QueryStatus to)
  {
    if (Status != from)
    {
      throw new InvalidOperationException(
        $"Invalid transition from {Status} to {to}; expected from {from}.");
    }
    Status = to;
  }
}

public enum QueryStatus
{
  Pending,
  Clarifying,
  Generated,
  Executed,
  Failed,
}
