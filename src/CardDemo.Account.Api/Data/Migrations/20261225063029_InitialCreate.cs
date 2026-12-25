using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CardDemo.Account.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "accounts",
                columns: table => new
                {
                    acct_id = table.Column<long>(type: "bigint", nullable: false),
                    active_status = table.Column<char>(type: "char(1)", nullable: false),
                    curr_bal = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    credit_limit = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    cash_credit_limit = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    open_date = table.Column<DateOnly>(type: "date", nullable: true),
                    expiration_date = table.Column<DateOnly>(type: "date", nullable: true),
                    reissue_date = table.Column<DateOnly>(type: "date", nullable: true),
                    curr_cyc_credit = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    curr_cyc_debit = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    addr_zip = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    group_id = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_accounts", x => x.acct_id);
                });

            migrationBuilder.CreateTable(
                name: "customers",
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
                    phone1 = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: true),
                    phone2 = table.Column<string>(type: "character varying(15)", maxLength: 15, nullable: true),
                    ssn = table.Column<string>(type: "character varying(9)", maxLength: 9, nullable: true),
                    govt_id = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    dob = table.Column<DateOnly>(type: "date", nullable: true),
                    eft_account_id = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    pri_card_holder_ind = table.Column<char>(type: "char(1)", nullable: true),
                    fico_score = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_customers", x => x.cust_id);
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

            migrationBuilder.CreateIndex(
                name: "IX_outbox_published_at",
                table: "outbox",
                column: "published_at");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "accounts");

            migrationBuilder.DropTable(
                name: "customers");

            migrationBuilder.DropTable(
                name: "inbox");

            migrationBuilder.DropTable(
                name: "outbox");
        }
    }
}
