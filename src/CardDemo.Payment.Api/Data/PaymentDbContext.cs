using System.Globalization;
using CardDemo.BuildingBlocks.Inbox;
using CardDemo.BuildingBlocks.Outbox;
using CardDemo.Payment.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace CardDemo.Payment.Api.Data;

public sealed class PaymentDbContext(DbContextOptions<PaymentDbContext> options)
    : DbContext(options), IMessagingDbContext
{
    public const string PaymentTranIdSequenceName = "payments_tran_id_seq";

    private static long _inMemoryTranIdSeq;

    public DbSet<Entities.Payment> Payments => Set<Entities.Payment>();
    public DbSet<AccountProjection> AccountProjections => Set<AccountProjection>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<InboxMessage> InboxMessages => Set<InboxMessage>();

    public async Task<string> NextTransactionIdAsync(CancellationToken cancellationToken = default)
    {
        while (true)
        {
            var nextSeq = Database.IsNpgsql()
                ? await Database.SqlQueryRaw<long>($"SELECT nextval('{PaymentTranIdSequenceName}') AS \"Value\"").SingleAsync(cancellationToken)
                : Interlocked.Increment(ref _inMemoryTranIdSeq);

            var candidate = $"PAY{nextSeq.ToString("D13", CultureInfo.InvariantCulture)}";
            if (!await Payments.AnyAsync(p => p.TranId == candidate, cancellationToken))
            {
                return candidate;
            }
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var isNpgsql = Database.IsNpgsql();

        if (isNpgsql)
        {
            modelBuilder.HasSequence<long>(PaymentTranIdSequenceName).StartsAt(1).IncrementsBy(1);
        }

        modelBuilder.Entity<Entities.Payment>(b =>
        {
            b.ToTable("payments");
            b.HasKey(x => x.PaymentId);
            b.Property(x => x.PaymentId).HasColumnName("payment_id").ValueGeneratedNever();
            b.Property(x => x.AcctId).HasColumnName("acct_id");
            b.Property(x => x.Amount).HasColumnName("amount").HasPrecision(12, 2);
            b.Property(x => x.TranId).HasColumnName("tran_id").HasMaxLength(16).IsRequired();
            b.Property(x => x.Status).HasColumnName("status").HasMaxLength(16).HasDefaultValue(PaymentStatus.Pending).IsRequired();
            b.Property(x => x.PaidTs).HasColumnName("paid_ts");

            b.HasIndex(x => x.AcctId).HasDatabaseName("ix_payments_acct_id");
            b.HasIndex(x => x.PaidTs).HasDatabaseName("ix_payments_paid_ts");
            b.HasIndex(x => x.TranId).IsUnique().HasDatabaseName("ux_payments_tran_id");
            var pendingIndex = b.HasIndex(x => x.AcctId).IsUnique().HasDatabaseName("ux_payments_acct_id_pending");
            if (isNpgsql)
            {
                pendingIndex.HasFilter("status = 'PENDING'");
            }
        });

        modelBuilder.Entity<AccountProjection>(b =>
        {
            b.ToTable("account_projection");
            b.HasKey(x => x.AcctId);
            b.Property(x => x.AcctId).HasColumnName("acct_id").ValueGeneratedNever();
            var status = b.Property(x => x.Status).HasColumnName("status").IsRequired();
            if (isNpgsql)
            {
                status.HasColumnType("char(1)");
            }
            b.Property(x => x.CurrBal).HasColumnName("curr_bal").HasPrecision(12, 2);
            b.Property(x => x.LastEventOccurredAt).HasColumnName("last_event_occurred_at");
        });

        modelBuilder.ConfigureOutboxAndInbox(usePostgresJsonb: isNpgsql);
    }
}
