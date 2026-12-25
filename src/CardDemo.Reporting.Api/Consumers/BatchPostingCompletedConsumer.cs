using CardDemo.BuildingBlocks.Inbox;
using CardDemo.Contracts.Events;
using CardDemo.Reporting.Api.Data;
using CardDemo.Reporting.Api.Entities;
using MassTransit;
using Microsoft.EntityFrameworkCore;

namespace CardDemo.Reporting.Api.Consumers;

public sealed class BatchPostingCompletedConsumer(
    ReportingDbContext db,
    IInboxStore inboxStore,
    ILogger<BatchPostingCompletedConsumer> logger) : IConsumer<BatchPostingCompleted>
{
    public async Task Consume(ConsumeContext<BatchPostingCompleted> context)
    {
        var evt = context.Message;
        var ct = context.CancellationToken;
        var isRelational = db.Database.IsRelational();

        await using var transaction = isRelational
            ? await db.Database.BeginTransactionAsync(ct)
            : null;

        if (!await inboxStore.TryRecordAsync(evt.EventId, ct))
        {
            logger.LogDebug("Skipping duplicate batch.posting.completed event {EventId}.", evt.EventId);
            return;
        }

        var existing = await db.BatchPostingRuns.FirstOrDefaultAsync(r => r.EventId == evt.EventId, ct);
        if (existing is null)
        {
            db.BatchPostingRuns.Add(new BatchPostingRun
            {
                EventId = evt.EventId,
                RunDate = evt.RunDate,
                TranCount = evt.TranCount,
                RejectedCount = evt.RejectedCount,
                CompletedAt = evt.OccurredAt.ToUniversalTime()
            });
        }

        await db.SaveChangesAsync(ct);

        if (transaction is not null)
        {
            await transaction.CommitAsync(ct);
        }

        logger.LogInformation(
            "Recorded batch.posting.completed for {RunDate}: {TranCount} posted, {RejectedCount} rejected.",
            evt.RunDate,
            evt.TranCount,
            evt.RejectedCount);
    }
}
