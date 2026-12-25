using CardDemo.BuildingBlocks.Caching;
using CardDemo.BuildingBlocks.Inbox;
using CardDemo.Contracts.Events;
using MassTransit;

namespace CardDemo.Card.Api.Consumers;

public sealed class CardXrefUpsertedCacheInvalidationConsumer(
    IInboxStore inboxStore,
    ICacheService cache,
    ILogger<CardXrefUpsertedCacheInvalidationConsumer> logger) : IConsumer<CardXrefUpserted>
{
    public async Task Consume(ConsumeContext<CardXrefUpserted> context)
    {
        var evt = context.Message;
        var ct = context.CancellationToken;

        if (!await inboxStore.TryRecordAsync(evt.EventId, ct))
        {
            logger.LogDebug("Skipping duplicate card.xref.upserted event {EventId}.", evt.EventId);
            return;
        }

        await cache.RemoveAsync(CacheKeys.Xref(evt.CardNum), ct);
    }
}
