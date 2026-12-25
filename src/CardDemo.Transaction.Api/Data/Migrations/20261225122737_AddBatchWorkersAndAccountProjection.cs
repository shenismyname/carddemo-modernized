using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CardDemo.Transaction.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddBatchWorkersAndAccountProjection : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "account_projection",
                columns: table => new
                {
                    acct_id = table.Column<long>(type: "bigint", nullable: false),
                    status = table.Column<char>(type: "char(1)", nullable: false),
                    curr_bal = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    credit_limit = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    group_id = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    last_event_occurred_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_account_projection", x => x.acct_id);
                });

            migrationBuilder.CreateTable(
                name: "batch_job_runs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    job_name = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    run_key = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    status = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    processed_count = table.Column<int>(type: "integer", nullable: false),
                    rejected_count = table.Column<int>(type: "integer", nullable: false),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    error_message = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_batch_job_runs", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "disclosure_groups",
                columns: table => new
                {
                    acct_group_id = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    type_cd = table.Column<string>(type: "char(2)", maxLength: 2, nullable: false),
                    cat_cd = table.Column<int>(type: "integer", nullable: false),
                    interest_rate = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_disclosure_groups", x => new { x.acct_group_id, x.type_cd, x.cat_cd });
                });

            migrationBuilder.CreateTable(
                name: "pending_batch_transactions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    run_date = table.Column<DateOnly>(type: "date", nullable: false),
                    tran_id = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    type_cd = table.Column<string>(type: "char(2)", maxLength: 2, nullable: false),
                    cat_cd = table.Column<int>(type: "integer", nullable: false),
                    source = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    description = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    amt = table.Column<decimal>(type: "numeric(11,2)", precision: 11, scale: 2, nullable: false),
                    merchant_id = table.Column<long>(type: "bigint", nullable: true),
                    merchant_name = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    merchant_city = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    merchant_zip = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    card_num = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    orig_ts = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    status = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    processed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_pending_batch_transactions", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "rejected_transactions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    batch_run_id = table.Column<Guid>(type: "uuid", nullable: false),
                    run_date = table.Column<DateOnly>(type: "date", nullable: false),
                    tran_id = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    card_num = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    type_cd = table.Column<string>(type: "char(2)", maxLength: 2, nullable: false),
                    cat_cd = table.Column<int>(type: "integer", nullable: false),
                    amt = table.Column<decimal>(type: "numeric(11,2)", precision: 11, scale: 2, nullable: false),
                    orig_ts = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    reason_code = table.Column<int>(type: "integer", nullable: false),
                    reason_description = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    rejected_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_rejected_transactions", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ux_batch_job_runs_job_name_run_key",
                table: "batch_job_runs",
                columns: new[] { "job_name", "run_key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_pending_batch_transactions_run_date_status",
                table: "pending_batch_transactions",
                columns: new[] { "run_date", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_rejected_transactions_batch_run_id",
                table: "rejected_transactions",
                column: "batch_run_id");

            migrationBuilder.CreateIndex(
                name: "ix_rejected_transactions_run_date",
                table: "rejected_transactions",
                column: "run_date");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "account_projection");

            migrationBuilder.DropTable(
                name: "batch_job_runs");

            migrationBuilder.DropTable(
                name: "disclosure_groups");

            migrationBuilder.DropTable(
                name: "pending_batch_transactions");

            migrationBuilder.DropTable(
                name: "rejected_transactions");
        }
    }
}
