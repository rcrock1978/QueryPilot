using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using QueryPilot.Infrastructure.Persistence;

namespace QueryPilot.Infrastructure.Messaging;

/// <summary>
/// Transactional outbox relay. Polls the outbox_events table for
/// unpublished events and forwards them to Service Bus via MassTransit.
/// Per Constitution V (auditability) and the events contract
/// (specs/001-nl2sql-copilot/contracts/events.md), all state changes
/// that cross Postgres → Service Bus flow through here.
/// </summary>
public sealed class OutboxRelayService(
  QueryPilotDbContext db,
  IPublishEndpoint publishEndpoint,
  ILogger<OutboxRelayService> logger) : BackgroundService
{
  private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(500);
  private const int BatchSize = 100;

  protected override async Task ExecuteAsync(CancellationToken stoppingToken)
  {
    while (!stoppingToken.IsCancellationRequested)
    {
      try
      {
        await DrainOnceAsync(stoppingToken).ConfigureAwait(false);
      }
      catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
      {
        // graceful shutdown
      }
      catch (Exception ex)
      {
        logger.LogError(ex, "Outbox relay iteration failed");
      }

      try
      {
        await Task.Delay(PollInterval, stoppingToken).ConfigureAwait(false);
      }
      catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
      {
        break;
      }
    }
  }

  private async Task DrainOnceAsync(CancellationToken ct)
  {
    var pending = await db.OutboxEvents
      .Where(e => e.DispatchedAt == null)
      .OrderBy(e => e.CreatedAt)
      .Take(BatchSize)
      .ToListAsync(ct)
      .ConfigureAwait(false);

    foreach (var ev in pending)
    {
      var payload = JsonSerializer.Deserialize<JsonElement>(ev.Payload.GetRawText());
      await publishEndpoint.Publish(payload, ctx =>
      {
        ctx.SetMessageId(ev.Id);
        ctx.Headers.Set("x-tenant-id", ev.AggregateId.ToString());
      }, ct).ConfigureAwait(false);

      ev.MarkDispatched();
    }

    if (pending.Count > 0)
    {
      await db.SaveChangesAsync(ct).ConfigureAwait(false);
    }
  }
}
