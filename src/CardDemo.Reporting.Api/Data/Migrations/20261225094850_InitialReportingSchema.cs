using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CardDemo.Reporting.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialReportingSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "batch_posting_runs",
                columns: table => new
                {
                    event_id = table.Column<Guid>(type: "uuid", nullable: false),
                    run_date = table.Column<DateOnly>(type: "date", nullable: false),
                    tran_count = table.Column<int>(type: "integer", nullable: false),
                    rejected_count = table.Column<int>(type: "integer", nullable: false),
                    completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_batch_posting_runs", x => x.event_id);
                });

            migrationBuilder.CreateTable(
                name: "dim_account",
                columns: table => new
                {
                    acct_id = table.Column<long>(type: "bigint", nullable: false),
                    active_status = table.Column<char>(type: "char(1)", nullable: false),
                    curr_bal = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    credit_limit = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    group_id = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_dim_account", x => x.acct_id);
                });

            migrationBuilder.CreateTable(
                name: "dim_card",
                columns: table => new
                {
                    card_num = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    acct_id = table.Column<long>(type: "bigint", nullable: false),
                    cust_id = table.Column<long>(type: "bigint", nullable: true),
                    embossed_name = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    expiration_date = table.Column<DateOnly>(type: "date", nullable: true),
                    active_status = table.Column<char>(type: "char(1)", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_dim_card", x => x.card_num);
                });

            migrationBuilder.CreateTable(
                name: "dim_customer",
                columns: table => new
                {
                    cust_id = table.Column<long>(type: "bigint", nullable: false),
                    first_name = table.Column<string>(type: "character varying(25)", maxLength: 25, nullable: false),
                    middle_name = table.Column<string>(type: "character varying(25)", maxLength: 25, nullable: true),
                    last_name = table.Column<string>(type: "character varying(25)", maxLength: 25, nullable: false),
                    addr_line1 = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    addr_line2 = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    addr_line3 = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    state_cd = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: true),
                    country_cd = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: true),
                    zip = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    ssn_masked = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    fico_score = table.Column<int>(type: "integer", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_dim_customer", x => x.cust_id);
                });

            migrationBuilder.CreateTable(
                name: "dim_user",
                columns: table => new
                {
                    user_id = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: false),
                    first_name = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    last_name = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    user_type = table.Column<char>(type: "char(1)", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_dim_user", x => x.user_id);
                });

            migrationBuilder.CreateTable(
                name: "fact_transactions",
                columns: table => new
                {
                    tran_id = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    type_cd = table.Column<string>(type: "char(2)", maxLength: 2, nullable: false),
                    cat_cd = table.Column<int>(type: "integer", nullable: false),
                    amt = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    card_num = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    acct_id = table.Column<long>(type: "bigint", nullable: false),
                    cust_id = table.Column<long>(type: "bigint", nullable: true),
                    merchant_id = table.Column<long>(type: "bigint", nullable: true),
                    merchant_name = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    merchant_city = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    merchant_zip = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    orig_ts = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    event_source = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_fact_transactions", x => x.tran_id);
                });

            migrationBuilder.CreateTable(
                name: "inbox",
                columns: table => new
                {
                    event_id = table.Column<Guid>(type: "uuid", nullable: false),
                    processed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_inbox", x => x.event_id);
                });

            migrationBuilder.CreateTable(
                name: "outbox",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    event_type = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    payload = table.Column<string>(type: "jsonb", nullable: false),
                    occurred_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    published_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_outbox", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "statements",
                columns: table => new
                {
                    statement_id = table.Column<Guid>(type: "uuid", nullable: false),
                    acct_id = table.Column<long>(type: "bigint", nullable: false),
                    period = table.Column<string>(type: "character varying(7)", maxLength: 7, nullable: false),
                    period_start = table.Column<DateOnly>(type: "date", nullable: false),
                    period_end = table.Column<DateOnly>(type: "date", nullable: false),
                    opening_bal = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    closing_bal = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    total_debits = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    total_credits = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    tran_count = table.Column<int>(type: "integer", nullable: false),
                    statement_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    generated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_statements", x => x.statement_id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_batch_posting_runs_run_date",
                table: "batch_posting_runs",
                column: "run_date");

            migrationBuilder.CreateIndex(
                name: "ix_dim_card_acct_id",
                table: "dim_card",
                column: "acct_id");

            migrationBuilder.CreateIndex(
                name: "ix_dim_card_cust_id",
                table: "dim_card",
                column: "cust_id");

            migrationBuilder.CreateIndex(
                name: "ix_fact_transactions_acct_id",
                table: "fact_transactions",
                column: "acct_id");

            migrationBuilder.CreateIndex(
                name: "ix_fact_transactions_card_num",
                table: "fact_transactions",
                column: "card_num");

            migrationBuilder.CreateIndex(
                name: "ix_fact_transactions_orig_ts",
                table: "fact_transactions",
                column: "orig_ts");

            migrationBuilder.CreateIndex(
                name: "IX_outbox_published_at",
                table: "outbox",
                column: "published_at");

            migrationBuilder.CreateIndex(
                name: "ix_statements_period",
                table: "statements",
                column: "period");

            migrationBuilder.CreateIndex(
                name: "ux_statements_acct_id_period",
                table: "statements",
                columns: new[] { "acct_id", "period" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "batch_posting_runs");

            migrationBuilder.DropTable(
                name: "dim_account");

            migrationBuilder.DropTable(
                name: "dim_card");

            migrationBuilder.DropTable(
                name: "dim_customer");

            migrationBuilder.DropTable(
                name: "dim_user");

            migrationBuilder.DropTable(
                name: "fact_transactions");

            migrationBuilder.DropTable(
                name: "inbox");

            migrationBuilder.DropTable(
                name: "outbox");

            migrationBuilder.DropTable(
                name: "statements");
        }
    }
}
