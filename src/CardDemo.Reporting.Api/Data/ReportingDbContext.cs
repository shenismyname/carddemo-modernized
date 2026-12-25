using CardDemo.BuildingBlocks.Inbox;
using CardDemo.BuildingBlocks.Outbox;
using CardDemo.Reporting.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace CardDemo.Reporting.Api.Data;

public sealed class ReportingDbContext(DbContextOptions<ReportingDbContext> options)
    : DbContext(options), IMessagingDbContext
{
    public DbSet<FactTransaction> FactTransactions => Set<FactTransaction>();
    public DbSet<DimAccount> DimAccounts => Set<DimAccount>();
    public DbSet<DimCustomer> DimCustomers => Set<DimCustomer>();
    public DbSet<DimCard> DimCards => Set<DimCard>();
    public DbSet<DimUser> DimUsers => Set<DimUser>();
    public DbSet<Statement> Statements => Set<Statement>();
    public DbSet<BatchPostingRun> BatchPostingRuns => Set<BatchPostingRun>();
    public DbSet<BatchJobRun> BatchJobRuns => Set<BatchJobRun>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<InboxMessage> InboxMessages => Set<InboxMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var isNpgsql = Database.IsNpgsql();

        modelBuilder.Entity<FactTransaction>(b =>
        {
            b.ToTable("fact_transactions");
            b.HasKey(x => x.TranId);
            b.Property(x => x.TranId).HasColumnName("tran_id").HasMaxLength(16).ValueGeneratedNever();
            var typeCd = b.Property(x => x.TypeCd).HasColumnName("type_cd").HasMaxLength(2).IsRequired();
            if (isNpgsql)
            {
                typeCd.HasColumnType("char(2)");
            }
            b.Property(x => x.CatCd).HasColumnName("cat_cd");
            b.Property(x => x.Amt).HasColumnName("amt").HasPrecision(12, 2);
            b.Property(x => x.CardNum).HasColumnName("card_num").HasMaxLength(16);
            b.Property(x => x.AcctId).HasColumnName("acct_id");
            b.Property(x => x.CustId).HasColumnName("cust_id");
            b.Property(x => x.MerchantId).HasColumnName("merchant_id");
            b.Property(x => x.MerchantName).HasColumnName("merchant_name").HasMaxLength(50);
            b.Property(x => x.MerchantCity).HasColumnName("merchant_city").HasMaxLength(50);
            b.Property(x => x.MerchantZip).HasColumnName("merchant_zip").HasMaxLength(10);
            b.Property(x => x.OrigTs).HasColumnName("orig_ts");
            b.Property(x => x.EventSource).HasColumnName("event_source").HasMaxLength(30).IsRequired();

            b.HasIndex(x => x.OrigTs).HasDatabaseName("ix_fact_transactions_orig_ts");
            b.HasIndex(x => x.AcctId).HasDatabaseName("ix_fact_transactions_acct_id");
            b.HasIndex(x => x.CardNum).HasDatabaseName("ix_fact_transactions_card_num");
        });

        modelBuilder.Entity<DimAccount>(b =>
        {
            b.ToTable("dim_account");
            b.HasKey(x => x.AcctId);
            b.Property(x => x.AcctId).HasColumnName("acct_id").ValueGeneratedNever();
            var status = b.Property(x => x.ActiveStatus).HasColumnName("active_status");
            if (isNpgsql)
            {
                status.HasColumnType("char(1)");
            }
            b.Property(x => x.CurrBal).HasColumnName("curr_bal").HasPrecision(12, 2);
            b.Property(x => x.CreditLimit).HasColumnName("credit_limit").HasPrecision(12, 2);
            b.Property(x => x.GroupId).HasColumnName("group_id").HasMaxLength(10);
            b.Property(x => x.UpdatedAt).HasColumnName("updated_at");
        });

        modelBuilder.Entity<DimCustomer>(b =>
        {
            b.ToTable("dim_customer");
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
            b.Property(x => x.SsnMasked).HasColumnName("ssn_masked").HasMaxLength(20);
            b.Property(x => x.FicoScore).HasColumnName("fico_score");
            b.Property(x => x.UpdatedAt).HasColumnName("updated_at");
        });

        modelBuilder.Entity<DimCard>(b =>
        {
            b.ToTable("dim_card");
            b.HasKey(x => x.CardNum);
            b.Property(x => x.CardNum).HasColumnName("card_num").HasMaxLength(16).ValueGeneratedNever();
            b.Property(x => x.AcctId).HasColumnName("acct_id");
            b.Property(x => x.CustId).HasColumnName("cust_id");
            b.Property(x => x.EmbossedName).HasColumnName("embossed_name").HasMaxLength(50);
            b.Property(x => x.ExpirationDate).HasColumnName("expiration_date");
            var status = b.Property(x => x.ActiveStatus).HasColumnName("active_status");
            if (isNpgsql)
            {
                status.HasColumnType("char(1)");
            }
            b.Property(x => x.UpdatedAt).HasColumnName("updated_at");

            b.HasIndex(x => x.AcctId).HasDatabaseName("ix_dim_card_acct_id");
            b.HasIndex(x => x.CustId).HasDatabaseName("ix_dim_card_cust_id");
        });

        modelBuilder.Entity<DimUser>(b =>
        {
            b.ToTable("dim_user");
            b.HasKey(x => x.UserId);
            b.Property(x => x.UserId).HasColumnName("user_id").HasMaxLength(8).ValueGeneratedNever();
            b.Property(x => x.FirstName).HasColumnName("first_name").HasMaxLength(20).IsRequired();
            b.Property(x => x.LastName).HasColumnName("last_name").HasMaxLength(20).IsRequired();
            var userType = b.Property(x => x.UserType).HasColumnName("user_type");
            if (isNpgsql)
            {
                userType.HasColumnType("char(1)");
            }
            b.Property(x => x.IsDeleted).HasColumnName("is_deleted").HasDefaultValue(false);
            b.Property(x => x.UpdatedAt).HasColumnName("updated_at");
        });

        modelBuilder.Entity<Statement>(b =>
        {
            b.ToTable("statements");
            b.HasKey(x => x.StatementId);
            b.Property(x => x.StatementId).HasColumnName("statement_id").ValueGeneratedNever();
            b.Property(x => x.AcctId).HasColumnName("acct_id");
            b.Property(x => x.Period).HasColumnName("period").HasMaxLength(7).IsRequired();
            b.Property(x => x.PeriodStart).HasColumnName("period_start");
            b.Property(x => x.PeriodEnd).HasColumnName("period_end");
            b.Property(x => x.OpeningBal).HasColumnName("opening_bal").HasPrecision(12, 2);
            b.Property(x => x.ClosingBal).HasColumnName("closing_bal").HasPrecision(12, 2);
            b.Property(x => x.TotalDebits).HasColumnName("total_debits").HasPrecision(12, 2);
            b.Property(x => x.TotalCredits).HasColumnName("total_credits").HasPrecision(12, 2);
            b.Property(x => x.TranCount).HasColumnName("tran_count");
            b.Property(x => x.StatementUrl).HasColumnName("statement_url").HasMaxLength(500);
            b.Property(x => x.PlainTextContent).HasColumnName("plain_text_content");
            b.Property(x => x.HtmlContent).HasColumnName("html_content");
            b.Property(x => x.GeneratedAt).HasColumnName("generated_at");

            b.HasIndex(x => new { x.AcctId, x.Period })
                .IsUnique()
                .HasDatabaseName("ux_statements_acct_id_period");
            b.HasIndex(x => x.Period).HasDatabaseName("ix_statements_period");
        });

        modelBuilder.Entity<BatchPostingRun>(b =>
        {
            b.ToTable("batch_posting_runs");
            b.HasKey(x => x.EventId);
            b.Property(x => x.EventId).HasColumnName("event_id").ValueGeneratedNever();
            b.Property(x => x.RunDate).HasColumnName("run_date");
            b.Property(x => x.TranCount).HasColumnName("tran_count");
            b.Property(x => x.RejectedCount).HasColumnName("rejected_count");
            b.Property(x => x.CompletedAt).HasColumnName("completed_at");

            b.HasIndex(x => x.RunDate).HasDatabaseName("ix_batch_posting_runs_run_date");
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
