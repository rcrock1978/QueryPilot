using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using QueryPilot.Domain.Messaging;

namespace QueryPilot.Infrastructure.Persistence.Configurations;

internal sealed class OutboxEventConfiguration : IEntityTypeConfiguration<OutboxEvent>
{
  public void Configure(EntityTypeBuilder<OutboxEvent> b)
  {
    b.ToTable("outbox_events");
    b.HasKey(x => x.Id);
    b.Property(x => x.Id).HasColumnName("id");
    b.Property(x => x.AggregateId).HasColumnName("aggregate_id");
    b.Property(x => x.EventType).HasColumnName("event_type").IsRequired();
    b.Property(x => x.Payload).HasColumnName("payload").HasColumnType("jsonb");
    b.Property(x => x.CreatedAt).HasColumnName("created_at");
    b.Property(x => x.DispatchedAt).HasColumnName("dispatched_at");
  }
}
