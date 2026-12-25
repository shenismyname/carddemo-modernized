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

        modelBuilder.Entity<DisclosureGroup>(b =>
        {
            b.ToTable("disclosure_groups");
            b.HasKey(x => new { x.AcctGroupId, x.TranTypeCd, x.TranCatCd });
            b.Property(x => x.AcctGroupId).HasColumnName("acct_group_id").HasMaxLength(10).ValueGeneratedNever().IsRequired();
            var tranTypeCd = b.Property(x => x.TranTypeCd).HasColumnName("tran_type_cd").HasMaxLength(2).ValueGeneratedNever().IsRequired();
            if (isNpgsql)
            {
                tranTypeCd.HasColumnType("char(2)");
            }
            b.Property(x => x.TranCatCd).HasColumnName("tran_cat_cd").ValueGeneratedNever();
            b.Property(x => x.InterestRate).HasColumnName("interest_rate").HasPrecision(6, 2);

            b.HasOne(x => x.TranCategory)
                .WithMany()
                .HasForeignKey(x => new { x.TranTypeCd, x.TranCatCd })
                .HasConstraintName("fk_disclosure_groups_tran_categories")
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

        modelBuilder.ConfigureOutboxAndInbox(usePostgresJsonb: isNpgsql);
    }
}
