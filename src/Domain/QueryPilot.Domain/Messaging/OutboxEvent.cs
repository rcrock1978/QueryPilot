using System;
using System.Text.Json;

namespace QueryPilot.Domain.Messaging;

/// <summary>
/// Transactional outbox row. The application writes to outbox_events in
/// the same Postgres transaction as the business state change; a relay
/// process publishes them to Service Bus. See
/// specs/001-nl2sql-copilot/contracts/events.md.
/// </summary>
public sealed class OutboxEvent
{
  public Guid Id { get; private set; } = Guid.NewGuid();
  public Guid AggregateId { get; private set; }
  public string EventType { get; private set; } = string.Empty;
  public JsonDocument Payload { get; private set; } = JsonDocument.Parse("{}");
  public DateTimeOffset CreatedAt { get; private set; } = DateTimeOffset.UtcNow;
  public DateTimeOffset? DispatchedAt { get; private set; }

  private OutboxEvent() { }

  public static OutboxEvent Create(Guid aggregateId, string eventType, JsonDocument payload)
  {
    if (string.IsNullOrWhiteSpace(eventType))
    {
      throw new ArgumentException("eventType required.", nameof(eventType));
    }
    return new OutboxEvent
    {
      AggregateId = aggregateId,
      EventType = eventType,
      Payload = payload,
    };
  }

  public void MarkDispatched() => DispatchedAt = DateTimeOffset.UtcNow;
}
