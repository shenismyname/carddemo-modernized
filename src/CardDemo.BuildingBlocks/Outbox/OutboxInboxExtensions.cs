using System.Text.Json;
using CardDemo.BuildingBlocks.Inbox;
using CardDemo.Contracts.Events;
using Microsoft.EntityFrameworkCore;

namespace CardDemo.BuildingBlocks.Outbox;

public interface IMessagingDbContext
{
    DbSet<OutboxMessage> OutboxMessages { get; }
    DbSet<InboxMessage> InboxMessages { get; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}

public static class OutboxInboxModelBuilderExtensions
{
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    public static void ConfigureOutboxAndInbox(this ModelBuilder modelBuilder, bool usePostgresJsonb = true)
    {
        modelBuilder.Entity<OutboxMessage>(b =>
        {
            b.ToTable("outbox");
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).HasColumnName("id");
            b.Property(x => x.EventType).HasColumnName("event_type").HasMaxLength(200).IsRequired();
            var payload = b.Property(x => x.Payload).HasColumnName("payload").IsRequired();
            if (usePostgresJsonb)
            {
                payload.HasColumnType("jsonb");
            }
            b.Property(x => x.OccurredAt).HasColumnName("occurred_at");
            b.Property(x => x.PublishedAt).HasColumnName("published_at");
            b.HasIndex(x => x.PublishedAt);
        });

        modelBuilder.Entity<InboxMessage>(b =>
        {
            b.ToTable("inbox");
            b.HasKey(x => x.EventId);
            b.Property(x => x.EventId).HasColumnName("event_id");
            b.Property(x => x.ProcessedAt).HasColumnName("processed_at");
        });
    }

    public static OutboxMessage CreateOutboxMessage<TEvent>(TEvent @event) where TEvent : IEvent
    {
        return new OutboxMessage
        {
            Id = @event.EventId,
            EventType = EventTypeRegistry.GetEventTypeName(@event.GetType()),
            Payload = JsonSerializer.Serialize(@event, @event.GetType(), SerializerOptions),
            OccurredAt = @event.OccurredAt,
            PublishedAt = null
        };
    }

    public static void EnqueueOutbox<TEvent>(this IMessagingDbContext dbContext, TEvent @event)
        where TEvent : IEvent
    {
        dbContext.OutboxMessages.Add(CreateOutboxMessage(@event));
    }
}
