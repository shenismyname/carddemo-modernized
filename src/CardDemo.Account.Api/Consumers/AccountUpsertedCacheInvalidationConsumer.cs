using CardDemo.BuildingBlocks.Caching;
using CardDemo.BuildingBlocks.Inbox;
using CardDemo.Contracts.Events;
using MassTransit;

namespace CardDemo.Account.Api.Consumers;

public sealed class AccountUpsertedCacheInvalidationConsumer(
    IInboxStore inboxStore,
    ICacheService cache,
    ILogger<AccountUpsertedCacheInvalidationConsumer> logger) : IConsumer<AccountUpserted>
{
    public async Task Consume(ConsumeContext<AccountUpserted> context)
    {
        var evt = context.Message;
        var ct = context.CancellationToken;

        if (!await inboxStore.TryRecordAsync(evt.EventId, ct))
        {
            logger.LogDebug("Skipping duplicate account.account.upserted event {EventId}.", evt.EventId);
            return;
        }

        await cache.RemoveAsync(CacheKeys.Account(evt.AcctId), ct);
    }
}
