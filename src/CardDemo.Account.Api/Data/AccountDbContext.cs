using CardDemo.Account.Api.Entities;
using CardDemo.BuildingBlocks.Inbox;
using CardDemo.BuildingBlocks.Outbox;
using Microsoft.EntityFrameworkCore;

namespace CardDemo.Account.Api.Data;

public sealed class AccountDbContext(DbContextOptions<AccountDbContext> options)
    : DbContext(options), IMessagingDbContext
{
    public const string AccountIdSequenceName = "accounts_acct_id_seq";
    public const string CustomerIdSequenceName = "customers_cust_id_seq";

    private static long _inMemoryAccountIdSeq;
    private static long _inMemoryCustomerIdSeq;

    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Entities.Account> Accounts => Set<Entities.Account>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<InboxMessage> InboxMessages => Set<InboxMessage>();

    public async Task<long> NextAccountIdAsync(CancellationToken cancellationToken = default)
    {
        while (true)
        {
            var nextId = Database.IsNpgsql()
                ? await Database.SqlQueryRaw<long>($"SELECT nextval('{AccountIdSequenceName}') AS \"Value\"").SingleAsync(cancellationToken)
                : Interlocked.Increment(ref _inMemoryAccountIdSeq);

            if (!await Accounts.AnyAsync(a => a.AcctId == nextId, cancellationToken))
            {
                return nextId;
            }
        }
    }

    public async Task<long> NextCustomerIdAsync(CancellationToken cancellationToken = default)
    {
        while (true)
        {
            var nextId = Database.IsNpgsql()
                ? await Database.SqlQueryRaw<long>($"SELECT nextval('{CustomerIdSequenceName}') AS \"Value\"").SingleAsync(cancellationToken)
                : Interlocked.Increment(ref _inMemoryCustomerIdSeq);

            if (!await Customers.AnyAsync(c => c.CustId == nextId, cancellationToken))
            {
                return nextId;
            }
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var isNpgsql = Database.IsNpgsql();

        if (isNpgsql)
        {
            modelBuilder.HasSequence<long>(AccountIdSequenceName).StartsAt(1).IncrementsBy(1);
            modelBuilder.HasSequence<long>(CustomerIdSequenceName).StartsAt(1).IncrementsBy(1);
        }

        modelBuilder.Entity<Customer>(b =>
        {
            b.ToTable("customers");
            b.HasKey(x => x.CustId);
            b.Property(x => x.CustId).HasColumnName("cust_id").ValueGeneratedNever();
            b.Property(x => x.FirstName).HasColumnName("first_name").HasMaxLength(25).IsRequired();
            b.Property(x => x.MiddleName).HasColumnName("middle_name").HasMaxLength(25);
            b.Property(x => x.LastName).HasColumnName("last_name").HasMaxLength(25).IsRequired();
            b.Property(x => x.AddrLine1).HasColumnName("addr_line1").HasMaxLength(50);
            b.Property(x => x.AddrLine2).HasColumnName("addr_line2").HasMaxLength(50);
            b.Property(x => x.AddrLine3).HasColumnName("addr_line3").HasMaxLength(50);
            b.Property(x => x.StateCd).HasColumnName("state_cd").HasMaxLength(2);
            b.Property(x => x.CountryCd).HasColumnName("country_cd").HasMaxLength(3);
            b.Property(x => x.Zip).HasColumnName("zip").HasMaxLength(10);
            b.Property(x => x.Phone1).HasColumnName("phone1").HasMaxLength(15);
            b.Property(x => x.Phone2).HasColumnName("phone2").HasMaxLength(15);
            b.Property(x => x.Ssn).HasColumnName("ssn").HasMaxLength(9);
            b.Property(x => x.GovtId).HasColumnName("govt_id").HasMaxLength(20);
            b.Property(x => x.Dob).HasColumnName("dob");
            b.Property(x => x.EftAccountId).HasColumnName("eft_account_id").HasMaxLength(10);
            var priInd = b.Property(x => x.PriCardHolderInd).HasColumnName("pri_card_holder_ind");
            if (isNpgsql)
            {
                priInd.HasColumnType("char(1)");
            }
            b.Property(x => x.FicoScore).HasColumnName("fico_score");
        });

        modelBuilder.Entity<Entities.Account>(b =>
        {
            b.ToTable("accounts");
            b.HasKey(x => x.AcctId);
            b.Property(x => x.AcctId).HasColumnName("acct_id").ValueGeneratedNever();
            var status = b.Property(x => x.ActiveStatus).HasColumnName("active_status");
            if (isNpgsql)
            {
                status.HasColumnType("char(1)");
            }
            b.Property(x => x.CurrBal).HasColumnName("curr_bal").HasPrecision(12, 2);
            b.Property(x => x.CreditLimit).HasColumnName("credit_limit").HasPrecision(12, 2);
            b.Property(x => x.CashCreditLimit).HasColumnName("cash_credit_limit").HasPrecision(12, 2);
            b.Property(x => x.OpenDate).HasColumnName("open_date");
            b.Property(x => x.ExpirationDate).HasColumnName("expiration_date");
            b.Property(x => x.ReissueDate).HasColumnName("reissue_date");
            b.Property(x => x.CurrCycCredit).HasColumnName("curr_cyc_credit").HasPrecision(12, 2);
            b.Property(x => x.CurrCycDebit).HasColumnName("curr_cyc_debit").HasPrecision(12, 2);
            b.Property(x => x.AddrZip).HasColumnName("addr_zip").HasMaxLength(10);
            b.Property(x => x.GroupId).HasColumnName("group_id").HasMaxLength(10);
        });

        modelBuilder.ConfigureOutboxAndInbox(usePostgresJsonb: isNpgsql);
    }
}
