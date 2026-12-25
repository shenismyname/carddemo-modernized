using CardDemo.BuildingBlocks.Inbox;
using CardDemo.Contracts.Events;
using CardDemo.Reporting.Api.Data;
using CardDemo.Reporting.Api.Entities;
using MassTransit;
using Microsoft.EntityFrameworkCore;

namespace CardDemo.Reporting.Api.Consumers;

public sealed class IdentityUserCreatedConsumer(
    ReportingDbContext db,
    IInboxStore inboxStore,
    ILogger<IdentityUserCreatedConsumer> logger) : IConsumer<IdentityUserCreated>
{
    public async Task Consume(ConsumeContext<IdentityUserCreated> context)
    {
        var evt = context.Message;
        var ct = context.CancellationToken;
        var isRelational = db.Database.IsRelational();

        await using var transaction = isRelational
            ? await db.Database.BeginTransactionAsync(ct)
            : null;

        if (!await inboxStore.TryRecordAsync(evt.EventId, ct))
        {
            logger.LogDebug("Skipping duplicate identity.user.created event {EventId}.", evt.EventId);
            return;
        }

        var userId = evt.UserId.Trim().ToUpperInvariant();
        var occurredAt = evt.OccurredAt.ToUniversalTime();
        var user = await db.DimUsers.FirstOrDefaultAsync(u => u.UserId == userId, ct);
        if (user is null)
        {
            db.DimUsers.Add(new DimUser
            {
                UserId = userId,
                FirstName = evt.FirstName.Trim(),
                LastName = evt.LastName.Trim(),
                UserType = char.ToUpperInvariant(evt.UserType),
                IsDeleted = false,
                UpdatedAt = occurredAt
            });
        }
        else if (occurredAt >= user.UpdatedAt)
        {
            user.FirstName = evt.FirstName.Trim();
            user.LastName = evt.LastName.Trim();
            user.UserType = char.ToUpperInvariant(evt.UserType);
            user.IsDeleted = false;
            user.UpdatedAt = occurredAt;
        }

        await db.SaveChangesAsync(ct);

        if (transaction is not null)
        {
            await transaction.CommitAsync(ct);
        }
    }
}

public sealed class IdentityUserUpdatedConsumer(
    ReportingDbContext db,
    IInboxStore inboxStore,
    ILogger<IdentityUserUpdatedConsumer> logger) : IConsumer<IdentityUserUpdated>
{
    public async Task Consume(ConsumeContext<IdentityUserUpdated> context)
    {
        var evt = context.Message;
        var ct = context.CancellationToken;
        var isRelational = db.Database.IsRelational();

        await using var transaction = isRelational
            ? await db.Database.BeginTransactionAsync(ct)
            : null;

        if (!await inboxStore.TryRecordAsync(evt.EventId, ct))
        {
            logger.LogDebug("Skipping duplicate identity.user.updated event {EventId}.", evt.EventId);
            return;
        }

        var userId = evt.UserId.Trim().ToUpperInvariant();
        var occurredAt = evt.OccurredAt.ToUniversalTime();
        var user = await db.DimUsers.FirstOrDefaultAsync(u => u.UserId == userId, ct);
        if (user is null)
        {
            db.DimUsers.Add(new DimUser
            {
                UserId = userId,
                FirstName = evt.FirstName.Trim(),
                LastName = evt.LastName.Trim(),
                UserType = char.ToUpperInvariant(evt.UserType),
                IsDeleted = false,
                UpdatedAt = occurredAt
            });
        }
        else if (occurredAt >= user.UpdatedAt)
        {
            user.FirstName = evt.FirstName.Trim();
            user.LastName = evt.LastName.Trim();
            user.UserType = char.ToUpperInvariant(evt.UserType);
            user.IsDeleted = false;
            user.UpdatedAt = occurredAt;
        }

        await db.SaveChangesAsync(ct);

        if (transaction is not null)
        {
            await transaction.CommitAsync(ct);
        }
    }
}

public sealed class IdentityUserDeletedConsumer(
    ReportingDbContext db,
    IInboxStore inboxStore,
    ILogger<IdentityUserDeletedConsumer> logger) : IConsumer<IdentityUserDeleted>
{
    public async Task Consume(ConsumeContext<IdentityUserDeleted> context)
    {
        var evt = context.Message;
        var ct = context.CancellationToken;
        var isRelational = db.Database.IsRelational();

        await using var transaction = isRelational
            ? await db.Database.BeginTransactionAsync(ct)
            : null;

        if (!await inboxStore.TryRecordAsync(evt.EventId, ct))
        {
            logger.LogDebug("Skipping duplicate identity.user.deleted event {EventId}.", evt.EventId);
            return;
        }

        var userId = evt.UserId.Trim().ToUpperInvariant();
        var occurredAt = evt.OccurredAt.ToUniversalTime();
        var user = await db.DimUsers.FirstOrDefaultAsync(u => u.UserId == userId, ct);
        if (user is null)
        {
            db.DimUsers.Add(new DimUser
            {
                UserId = userId,
                FirstName = string.Empty,
                LastName = string.Empty,
                UserType = 'U',
                IsDeleted = true,
                UpdatedAt = occurredAt
            });
        }
        else if (occurredAt >= user.UpdatedAt)
        {
            user.IsDeleted = true;
            user.UpdatedAt = occurredAt;
        }

        await db.SaveChangesAsync(ct);

        if (transaction is not null)
        {
            await transaction.CommitAsync(ct);
        }
    }
}
