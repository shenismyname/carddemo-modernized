using System.Globalization;
using CardDemo.BuildingBlocks.Inbox;
using CardDemo.BuildingBlocks.Outbox;
using CardDemo.Transaction.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace CardDemo.Transaction.Api.Data;

public sealed class TransactionDbContext(DbContextOptions<TransactionDbContext> options)
    : DbContext(options), IMessagingDbContext
{
    public const string TransactionIdSequenceName = "transactions_tran_id_seq";

    private static long _inMemoryTranIdSeq;

    public DbSet<Entities.Transaction> Transactions => Set<Entities.Transaction>();
    public DbSet<TranCatBal> TranCatBalances => Set<TranCatBal>();
    public DbSet<TranType> TranTypes => Set<TranType>();
    public DbSet<TranCategory> TranCategories => Set<TranCategory>();
    public DbSet<DisclosureGroup> DisclosureGroups => Set<DisclosureGroup>();
    public DbSet<CardProjection> CardProjections => Set<CardProjection>();
    public DbSet<AccountProjection> AccountProjections => Set<AccountProjection>();
    public DbSet<PendingBatchTransaction> PendingBatchTransactions => Set<PendingBatchTransaction>();
    public DbSet<RejectedTransaction> RejectedTransactions => Set<RejectedTransaction>();
    public DbSet<BatchJobRun> BatchJobRuns => Set<BatchJobRun>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<InboxMessage> InboxMessages => Set<InboxMessage>();

    public async Task<string> NextTransactionIdAsync(CancellationToken cancellationToken = default)
    {
        while (true)
        {
            var nextSeq = Database.IsNpgsql()
                ? await Database.SqlQueryRaw<long>($"SELECT nextval('{TransactionIdSequenceName}') AS \"Value\"").SingleAsync(cancellationToken)
                : Interlocked.Increment(ref _inMemoryTranIdSeq);

            var candidate = nextSeq.ToString("D16", CultureInfo.InvariantCulture);
            if (!await Transactions.AnyAsync(t => t.TranId == candidate, cancellationToken))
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
            modelBuilder.HasSequence<long>(TransactionIdSequenceName).StartsAt(1).IncrementsBy(1);
        }

        modelBuilder.Entity<Entities.Transaction>(b =>
        {
            b.ToTable("transactions");
            b.HasKey(x => x.TranId);
            b.Property(x => x.TranId).HasColumnName("tran_id").HasMaxLength(16).ValueGeneratedNever();
            var typeCd = b.Property(x => x.TypeCd).HasColumnName("type_cd").HasMaxLength(2).IsRequired();
            if (isNpgsql)
            {
                typeCd.HasColumnType("char(2)");
            }
            b.Property(x => x.CatCd).HasColumnName("cat_cd");
            b.Property(x => x.Source).HasColumnName("source").HasMaxLength(10);
            b.Property(x => x.Description).HasColumnName("description").HasMaxLength(100);
            b.Property(x => x.Amt).HasColumnName("amt").HasPrecision(11, 2);
            b.Property(x => x.MerchantId).HasColumnName("merchant_id");
            b.Property(x => x.MerchantName).HasColumnName("merchant_name").HasMaxLength(50);
            b.Property(x => x.MerchantCity).HasColumnName("merchant_city").HasMaxLength(50);
            b.Property(x => x.MerchantZip).HasColumnName("merchant_zip").HasMaxLength(10);
            b.Property(x => x.CardNum).HasColumnName("card_num").HasMaxLength(16).IsRequired();
            b.Property(x => x.OrigTs).HasColumnName("orig_ts");
            b.Property(x => x.ProcTs).HasColumnName("proc_ts");

            b.HasIndex(x => x.CardNum).HasDatabaseName("ix_transactions_card_num");
            b.HasIndex(x => x.OrigTs).HasDatabaseName("ix_transactions_orig_ts");
        });

        modelBuilder.Entity<TranCatBal>(b =>
        {
            b.ToTable("tran_cat_bal");
            b.HasKey(x => new { x.AcctId, x.TypeCd, x.CatCd });
            b.Property(x => x.AcctId).HasColumnName("acct_id").ValueGeneratedNever();
            var typeCd = b.Property(x => x.TypeCd).HasColumnName("type_cd").HasMaxLength(2).IsRequired();
            if (isNpgsql)
            {
                typeCd.HasColumnType("char(2)");
            }
            b.Property(x => x.CatCd).HasColumnName("cat_cd").ValueGeneratedNever();
            b.Property(x => x.Balance).HasColumnName("balance").HasPrecision(11, 2);
        });

        modelBuilder.Entity<TranType>(b =>
        {
            b.ToTable("tran_types");
            b.HasKey(x => x.TypeCd);
            var typeCd = b.Property(x => x.TypeCd).HasColumnName("type_cd").HasMaxLength(2).ValueGeneratedNever();
            if (isNpgsql)
            {
                typeCd.HasColumnType("char(2)");
            }
            b.Property(x => x.Description).HasColumnName("description").HasMaxLength(50).IsRequired();
        });

        modelBuilder.Entity<TranCategory>(b =>
        {
            b.ToTable("tran_categories");
            b.HasKey(x => new { x.TypeCd, x.CatCd });
            var typeCd = b.Property(x => x.TypeCd).HasColumnName("type_cd").HasMaxLength(2).IsRequired();
            if (isNpgsql)
            {
                typeCd.HasColumnType("char(2)");
            }
            b.Property(x => x.CatCd).HasColumnName("cat_cd").ValueGeneratedNever();
            b.Property(x => x.Description).HasColumnName("description").HasMaxLength(50).IsRequired();

            b.HasOne(x => x.TranType)
                .WithMany()
                .HasForeignKey(x => x.TypeCd)
                .HasConstraintName("fk_tran_categories_tran_types_type_cd")
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<CardProjection>(b =>
        {
            b.ToTable("card_projection");
            b.HasKey(x => x.CardNum);
            b.Property(x => x.CardNum).HasColumnName("card_num").HasMaxLength(16).ValueGeneratedNever();
            b.Property(x => x.AcctId).HasColumnName("acct_id");
            b.Property(x => x.CustId).HasColumnName("cust_id");

            b.HasIndex(x => x.AcctId).HasDatabaseName("ix_card_projection_acct_id");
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
            b.Property(x => x.CreditLimit).HasColumnName("credit_limit").HasPrecision(12, 2);
            b.Property(x => x.GroupId).HasColumnName("group_id").HasMaxLength(10);
            b.Property(x => x.LastEventOccurredAt).HasColumnName("last_event_occurred_at");
        });

        modelBuilder.Entity<DisclosureGroup>(b =>
        {
            b.ToTable("disclosure_groups");
            b.HasKey(x => new { x.AcctGroupId, x.TypeCd, x.CatCd });
            b.Property(x => x.AcctGroupId).HasColumnName("acct_group_id").HasMaxLength(10).ValueGeneratedNever();
            var typeCd = b.Property(x => x.TypeCd).HasColumnName("type_cd").HasMaxLength(2).IsRequired();
            if (isNpgsql)
            {
                typeCd.HasColumnType("char(2)");
            }
            b.Property(x => x.CatCd).HasColumnName("cat_cd").ValueGeneratedNever();
            b.Property(x => x.InterestRate).HasColumnName("interest_rate").HasPrecision(6, 2);
        });

        modelBuilder.Entity<PendingBatchTransaction>(b =>
        {
            b.ToTable("pending_batch_transactions");
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
            b.Property(x => x.RunDate).HasColumnName("run_date");
            b.Property(x => x.TranId).HasColumnName("tran_id").HasMaxLength(16);
            var typeCd = b.Property(x => x.TypeCd).HasColumnName("type_cd").HasMaxLength(2).IsRequired();
            if (isNpgsql)
            {
                typeCd.HasColumnType("char(2)");
            }
            b.Property(x => x.CatCd).HasColumnName("cat_cd");
            b.Property(x => x.Source).HasColumnName("source").HasMaxLength(10);
            b.Property(x => x.Description).HasColumnName("description").HasMaxLength(100);
            b.Property(x => x.Amt).HasColumnName("amt").HasPrecision(11, 2);
            b.Property(x => x.MerchantId).HasColumnName("merchant_id");
            b.Property(x => x.MerchantName).HasColumnName("merchant_name").HasMaxLength(50);
            b.Property(x => x.MerchantCity).HasColumnName("merchant_city").HasMaxLength(50);
            b.Property(x => x.MerchantZip).HasColumnName("merchant_zip").HasMaxLength(10);
            b.Property(x => x.CardNum).HasColumnName("card_num").HasMaxLength(16).IsRequired();
            b.Property(x => x.OrigTs).HasColumnName("orig_ts");
            b.Property(x => x.Status).HasColumnName("status").HasMaxLength(16).IsRequired();
            b.Property(x => x.ProcessedAt).HasColumnName("processed_at");

            b.HasIndex(x => new { x.RunDate, x.Status }).HasDatabaseName("ix_pending_batch_transactions_run_date_status");
        });

        modelBuilder.Entity<RejectedTransaction>(b =>
        {
            b.ToTable("rejected_transactions");
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
            b.Property(x => x.BatchRunId).HasColumnName("batch_run_id");
            b.Property(x => x.RunDate).HasColumnName("run_date");
            b.Property(x => x.TranId).HasColumnName("tran_id").HasMaxLength(16);
            b.Property(x => x.CardNum).HasColumnName("card_num").HasMaxLength(16).IsRequired();
            var typeCd = b.Property(x => x.TypeCd).HasColumnName("type_cd").HasMaxLength(2).IsRequired();
            if (isNpgsql)
            {
                typeCd.HasColumnType("char(2)");
            }
            b.Property(x => x.CatCd).HasColumnName("cat_cd");
            b.Property(x => x.Amt).HasColumnName("amt").HasPrecision(11, 2);
            b.Property(x => x.OrigTs).HasColumnName("orig_ts");
            b.Property(x => x.ReasonCode).HasColumnName("reason_code");
            b.Property(x => x.ReasonDescription).HasColumnName("reason_description").HasMaxLength(200).IsRequired();
            b.Property(x => x.RejectedAt).HasColumnName("rejected_at");

            b.HasIndex(x => x.RunDate).HasDatabaseName("ix_rejected_transactions_run_date");
            b.HasIndex(x => x.BatchRunId).HasDatabaseName("ix_rejected_transactions_batch_run_id");
        });

        modelBuilder.Entity<BatchJobRun>(b =>
        {
            b.ToTable("batch_job_runs");
            b.HasKey(x => x.Id);
            b.Property(x => x.Id).HasColumnName("id").ValueGeneratedNever();
            b.Property(x => x.JobName).HasColumnName("job_name").HasMaxLength(50).IsRequired();
            b.Property(x => x.RunKey).HasColumnName("run_key").HasMaxLength(32).IsRequired();
            b.Property(x => x.Status).HasColumnName("status").HasMaxLength(24).IsRequired();
            b.Property(x => x.ProcessedCount).HasColumnName("processed_count");
            b.Property(x => x.RejectedCount).HasColumnName("rejected_count");
            b.Property(x => x.StartedAt).HasColumnName("started_at");
            b.Property(x => x.CompletedAt).HasColumnName("completed_at");
            b.Property(x => x.ErrorMessage).HasColumnName("error_message").HasMaxLength(500);

            b.HasIndex(x => new { x.JobName, x.RunKey })
                .IsUnique()
                .HasDatabaseName("ux_batch_job_runs_job_name_run_key");
        });

        modelBuilder.ConfigureOutboxAndInbox(usePostgresJsonb: isNpgsql);
    }
}
