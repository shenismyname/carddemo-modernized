using CardDemo.Transaction.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace CardDemo.Transaction.Api.Data;

public static class TransactionDbInitializer
{
    // Reference values from legacy AWS CardDemo app/data/ASCII/trantype.txt and trancatg.txt.
    private static readonly TranType[] DefaultTranTypes =
    [
        new() { TypeCd = "01", Description = "Purchase" },
        new() { TypeCd = "02", Description = "Payment" },
        new() { TypeCd = "03", Description = "Credit" },
        new() { TypeCd = "04", Description = "Authorization" },
        new() { TypeCd = "05", Description = "Refund" },
        new() { TypeCd = "06", Description = "Reversal" },
        new() { TypeCd = "07", Description = "Adjustment" }
    ];

    private static readonly TranCategory[] DefaultTranCategories =
    [
        new() { TypeCd = "01", CatCd = 1, Description = "Regular Sales Draft" },
        new() { TypeCd = "01", CatCd = 2, Description = "Regular Cash Advance" },
        new() { TypeCd = "01", CatCd = 3, Description = "Convenience Check Debit" },
        new() { TypeCd = "01", CatCd = 4, Description = "ATM Cash Advance" },
        new() { TypeCd = "01", CatCd = 5, Description = "Interest Amount" },
        new() { TypeCd = "02", CatCd = 1, Description = "Cash payment" },
        new() { TypeCd = "02", CatCd = 2, Description = "Electronic payment" },
        new() { TypeCd = "02", CatCd = 3, Description = "Check payment" },
        new() { TypeCd = "03", CatCd = 1, Description = "Credit to Account" },
        new() { TypeCd = "03", CatCd = 2, Description = "Credit to Purchase balance" },
        new() { TypeCd = "03", CatCd = 3, Description = "Credit to Cash balance" },
        new() { TypeCd = "04", CatCd = 1, Description = "Zero dollar authorization" },
        new() { TypeCd = "04", CatCd = 2, Description = "Online purchase authorization" },
        new() { TypeCd = "04", CatCd = 3, Description = "Travel booking authorization" },
        new() { TypeCd = "05", CatCd = 1, Description = "Refund credit" },
        new() { TypeCd = "06", CatCd = 1, Description = "Fraud reversal" },
        new() { TypeCd = "06", CatCd = 2, Description = "Non-fraud reversal" },
        new() { TypeCd = "07", CatCd = 1, Description = "Sales draft credit adjustment" }
    ];

    // Disclosure group rates from legacy AWS CardDemo app/data/ASCII/discgrp.txt.
    private static readonly DisclosureGroup[] DefaultDisclosureGroups =
    [
        new() { AcctGroupId = "A000000000", TypeCd = "01", CatCd = 1, InterestRate = 15.00m },
        new() { AcctGroupId = "A000000000", TypeCd = "01", CatCd = 2, InterestRate = 25.00m },
        new() { AcctGroupId = "A000000000", TypeCd = "01", CatCd = 3, InterestRate = 25.00m },
        new() { AcctGroupId = "A000000000", TypeCd = "01", CatCd = 4, InterestRate = 25.00m },
        new() { AcctGroupId = "A000000000", TypeCd = "02", CatCd = 1, InterestRate = 0.00m },
        new() { AcctGroupId = "A000000000", TypeCd = "02", CatCd = 2, InterestRate = 0.00m },
        new() { AcctGroupId = "A000000000", TypeCd = "02", CatCd = 3, InterestRate = 0.00m },
        new() { AcctGroupId = "A000000000", TypeCd = "03", CatCd = 1, InterestRate = 0.00m },
        new() { AcctGroupId = "A000000000", TypeCd = "03", CatCd = 2, InterestRate = 0.00m },
        new() { AcctGroupId = "A000000000", TypeCd = "03", CatCd = 3, InterestRate = 0.00m },
        new() { AcctGroupId = "A000000000", TypeCd = "04", CatCd = 1, InterestRate = 15.00m },
        new() { AcctGroupId = "A000000000", TypeCd = "04", CatCd = 2, InterestRate = 15.00m },
        new() { AcctGroupId = "A000000000", TypeCd = "04", CatCd = 3, InterestRate = 15.00m },
        new() { AcctGroupId = "A000000000", TypeCd = "05", CatCd = 1, InterestRate = 15.00m },
        new() { AcctGroupId = "A000000000", TypeCd = "06", CatCd = 1, InterestRate = 15.00m },
        new() { AcctGroupId = "A000000000", TypeCd = "06", CatCd = 2, InterestRate = 15.00m },
        new() { AcctGroupId = "A000000000", TypeCd = "07", CatCd = 1, InterestRate = 15.00m },

        new() { AcctGroupId = "DEFAULT", TypeCd = "01", CatCd = 1, InterestRate = 15.00m },
        new() { AcctGroupId = "DEFAULT", TypeCd = "01", CatCd = 2, InterestRate = 25.00m },
        new() { AcctGroupId = "DEFAULT", TypeCd = "01", CatCd = 3, InterestRate = 25.00m },
        new() { AcctGroupId = "DEFAULT", TypeCd = "01", CatCd = 4, InterestRate = 25.00m },
        new() { AcctGroupId = "DEFAULT", TypeCd = "02", CatCd = 1, InterestRate = 0.00m },
        new() { AcctGroupId = "DEFAULT", TypeCd = "02", CatCd = 2, InterestRate = 0.00m },
        new() { AcctGroupId = "DEFAULT", TypeCd = "02", CatCd = 3, InterestRate = 0.00m },
        new() { AcctGroupId = "DEFAULT", TypeCd = "03", CatCd = 1, InterestRate = 0.00m },
        new() { AcctGroupId = "DEFAULT", TypeCd = "03", CatCd = 2, InterestRate = 0.00m },
        new() { AcctGroupId = "DEFAULT", TypeCd = "03", CatCd = 3, InterestRate = 0.00m },
        new() { AcctGroupId = "DEFAULT", TypeCd = "04", CatCd = 1, InterestRate = 15.00m },
        new() { AcctGroupId = "DEFAULT", TypeCd = "04", CatCd = 2, InterestRate = 15.00m },
        new() { AcctGroupId = "DEFAULT", TypeCd = "04", CatCd = 3, InterestRate = 15.00m },
        new() { AcctGroupId = "DEFAULT", TypeCd = "05", CatCd = 1, InterestRate = 15.00m },
        new() { AcctGroupId = "DEFAULT", TypeCd = "06", CatCd = 1, InterestRate = 15.00m },
        new() { AcctGroupId = "DEFAULT", TypeCd = "06", CatCd = 2, InterestRate = 15.00m },
        new() { AcctGroupId = "DEFAULT", TypeCd = "07", CatCd = 1, InterestRate = 0.00m },

        new() { AcctGroupId = "ZEROAPR", TypeCd = "01", CatCd = 1, InterestRate = 0.00m },
        new() { AcctGroupId = "ZEROAPR", TypeCd = "01", CatCd = 2, InterestRate = 0.00m },
        new() { AcctGroupId = "ZEROAPR", TypeCd = "01", CatCd = 3, InterestRate = 0.00m },
        new() { AcctGroupId = "ZEROAPR", TypeCd = "01", CatCd = 4, InterestRate = 0.00m },
        new() { AcctGroupId = "ZEROAPR", TypeCd = "02", CatCd = 1, InterestRate = 0.00m },
        new() { AcctGroupId = "ZEROAPR", TypeCd = "02", CatCd = 2, InterestRate = 0.00m },
        new() { AcctGroupId = "ZEROAPR", TypeCd = "02", CatCd = 3, InterestRate = 0.00m },
        new() { AcctGroupId = "ZEROAPR", TypeCd = "03", CatCd = 1, InterestRate = 0.00m },
        new() { AcctGroupId = "ZEROAPR", TypeCd = "03", CatCd = 2, InterestRate = 0.00m },
        new() { AcctGroupId = "ZEROAPR", TypeCd = "03", CatCd = 3, InterestRate = 0.00m },
        new() { AcctGroupId = "ZEROAPR", TypeCd = "04", CatCd = 1, InterestRate = 0.00m },
        new() { AcctGroupId = "ZEROAPR", TypeCd = "04", CatCd = 2, InterestRate = 0.00m },
        new() { AcctGroupId = "ZEROAPR", TypeCd = "04", CatCd = 3, InterestRate = 0.00m },
        new() { AcctGroupId = "ZEROAPR", TypeCd = "05", CatCd = 1, InterestRate = 0.00m },
        new() { AcctGroupId = "ZEROAPR", TypeCd = "06", CatCd = 1, InterestRate = 0.00m },
        new() { AcctGroupId = "ZEROAPR", TypeCd = "06", CatCd = 2, InterestRate = 0.00m },
        new() { AcctGroupId = "ZEROAPR", TypeCd = "07", CatCd = 1, InterestRate = 0.00m }
    ];

    public static async Task InitializeAsync(
        IServiceProvider services,
        CancellationToken cancellationToken = default)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TransactionDbContext>();

        if (db.Database.IsRelational())
        {
            await db.Database.MigrateAsync(cancellationToken);
        }
        else
        {
            await db.Database.EnsureCreatedAsync(cancellationToken);
        }

        await SeedReferenceDataAsync(db, cancellationToken);
    }

    public static async Task SeedReferenceDataAsync(
        TransactionDbContext db,
        CancellationToken cancellationToken = default)
    {
        var existingTypes = await db.TranTypes
            .AsNoTracking()
            .Select(t => t.TypeCd)
            .ToListAsync(cancellationToken);
        var typeSet = new HashSet<string>(existingTypes.Select(t => t.Trim()), StringComparer.Ordinal);

        var addedAny = false;
        foreach (var tranType in DefaultTranTypes)
        {
            if (typeSet.Add(tranType.TypeCd))
            {
                db.TranTypes.Add(new TranType
                {
                    TypeCd = tranType.TypeCd,
                    Description = tranType.Description
                });
                addedAny = true;
            }
        }

        if (addedAny)
        {
            await db.SaveChangesAsync(cancellationToken);
        }

        var existingCategories = await db.TranCategories
            .AsNoTracking()
            .Select(c => new { c.TypeCd, c.CatCd })
            .ToListAsync(cancellationToken);
        var catSet = new HashSet<(string TypeCd, int CatCd)>(
            existingCategories.Select(c => (c.TypeCd.Trim(), c.CatCd)));

        var addedCategories = false;
        foreach (var category in DefaultTranCategories)
        {
            if (catSet.Add((category.TypeCd, category.CatCd)))
            {
                db.TranCategories.Add(new TranCategory
                {
                    TypeCd = category.TypeCd,
                    CatCd = category.CatCd,
                    Description = category.Description
                });
                addedCategories = true;
            }
        }

        if (addedCategories)
        {
            await db.SaveChangesAsync(cancellationToken);
        }

        var existingGroups = await db.DisclosureGroups
            .AsNoTracking()
            .Select(g => new { g.AcctGroupId, g.TypeCd, g.CatCd })
            .ToListAsync(cancellationToken);
        var groupSet = new HashSet<(string AcctGroupId, string TypeCd, int CatCd)>(
            existingGroups.Select(g => (g.AcctGroupId.Trim(), g.TypeCd.Trim(), g.CatCd)));

        var addedGroups = false;
        foreach (var grp in DefaultDisclosureGroups)
        {
            if (groupSet.Add((grp.AcctGroupId, grp.TypeCd, grp.CatCd)))
            {
                db.DisclosureGroups.Add(new DisclosureGroup
                {
                    AcctGroupId = grp.AcctGroupId,
                    TypeCd = grp.TypeCd,
                    CatCd = grp.CatCd,
                    InterestRate = grp.InterestRate
                });
                addedGroups = true;
            }
        }

        if (addedGroups)
        {
            await db.SaveChangesAsync(cancellationToken);
        }
    }
}
