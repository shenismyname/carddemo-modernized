using CardDemo.BuildingBlocks.Outbox;
using Microsoft.EntityFrameworkCore;

namespace CardDemo.BuildingBlocks.Inbox;

public interface IInboxStore
{
    Task<bool> HasProcessedAsync(Guid eventId, CancellationToken cancellationToken = default);
    Task<bool> TryRecordAsync(Guid eventId, CancellationToken cancellationToken = default);
}

public sealed class EfInboxStore<TDbContext>(TDbContext dbContext) : IInboxStore
    where TDbContext : DbContext, IMessagingDbContext
{
    public Task<bool> HasProcessedAsync(Guid eventId, CancellationToken cancellationToken = default) =>
        dbContext.InboxMessages.AnyAsync(m => m.EventId == eventId, cancellationToken);

    public async Task<bool> TryRecordAsync(Guid eventId, CancellationToken cancellationToken = default)
    {
        if (await HasProcessedAsync(eventId, cancellationToken))
        {
            return false;
        }

        dbContext.InboxMessages.Add(new InboxMessage
        {
            EventId = eventId,
            ProcessedAt = DateTimeOffset.UtcNow
        });

        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException)
        {
            return false;
        }
    }
}
