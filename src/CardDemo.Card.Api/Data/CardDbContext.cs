using CardDemo.BuildingBlocks.Inbox;
using CardDemo.BuildingBlocks.Outbox;
using CardDemo.Card.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace CardDemo.Card.Api.Data;

public sealed class CardDbContext(DbContextOptions<CardDbContext> options)
    : DbContext(options), IMessagingDbContext
{
    public DbSet<Entities.Card> Cards => Set<Entities.Card>();
    public DbSet<CardXref> CardXrefs => Set<CardXref>();
    public DbSet<AccountProjection> AccountProjections => Set<AccountProjection>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<InboxMessage> InboxMessages => Set<InboxMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var isNpgsql = Database.IsNpgsql();

        modelBuilder.Entity<Entities.Card>(b =>
        {
            b.ToTable("cards");
            b.HasKey(x => x.CardNum);
            b.Property(x => x.CardNum).HasColumnName("card_num").HasMaxLength(16).ValueGeneratedNever();
            b.Property(x => x.AcctId).HasColumnName("acct_id");
            b.Property(x => x.CvvCd).HasColumnName("cvv_cd");
            b.Property(x => x.EmbossedName).HasColumnName("embossed_name").HasMaxLength(50).IsRequired();
            b.Property(x => x.ExpirationDate).HasColumnName("expiration_date");
            var activeStatus = b.Property(x => x.ActiveStatus).HasColumnName("active_status");
            if (isNpgsql)
            {
                activeStatus.HasColumnType("char(1)");
            }
            b.HasIndex(x => x.AcctId);
        });

        modelBuilder.Entity<CardXref>(b =>
        {
            b.ToTable("card_xref");
            b.HasKey(x => x.CardNum);
            b.Property(x => x.CardNum).HasColumnName("card_num").HasMaxLength(16).ValueGeneratedNever();
            b.Property(x => x.CustId).HasColumnName("cust_id");
            b.Property(x => x.AcctId).HasColumnName("acct_id");
            b.HasIndex(x => x.CustId);
            b.HasIndex(x => x.AcctId);
            b.HasOne<Entities.Card>()
                .WithOne()
                .HasForeignKey<CardXref>(x => x.CardNum)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AccountProjection>(b =>
        {
            b.ToTable("account_projection");
            b.HasKey(x => x.AcctId);
            b.Property(x => x.AcctId).HasColumnName("acct_id").ValueGeneratedNever();
            var status = b.Property(x => x.Status).HasColumnName("status");
            if (isNpgsql)
            {
                status.HasColumnType("char(1)");
            }
            b.Property(x => x.GroupId).HasColumnName("group_id").HasMaxLength(10);
            b.Property(x => x.LastEventOccurredAt).HasColumnName("last_event_occurred_at");
        });

        modelBuilder.ConfigureOutboxAndInbox(usePostgresJsonb: isNpgsql);
    }
}
