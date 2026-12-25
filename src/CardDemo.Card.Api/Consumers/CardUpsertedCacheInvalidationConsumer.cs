using CardDemo.BuildingBlocks.Caching;
using CardDemo.BuildingBlocks.Inbox;
using CardDemo.Contracts.Events;
using MassTransit;

namespace CardDemo.Card.Api.Consumers;

public sealed class CardUpsertedCacheInvalidationConsumer(
    IInboxStore inboxStore,
    ICacheService cache,
    ILogger<CardUpsertedCacheInvalidationConsumer> logger) : IConsumer<CardUpserted>
{
    public async Task Consume(ConsumeContext<CardUpserted> context)
    {
        var evt = context.Message;
        var ct = context.CancellationToken;

        if (!await inboxStore.TryRecordAsync(evt.EventId, ct))
        {
            logger.LogDebug("Skipping duplicate card.card.upserted event {EventId}.", evt.EventId);
            return;
        }

        await cache.RemoveAsync(CacheKeys.Card(evt.CardNum), ct);
    }
}
