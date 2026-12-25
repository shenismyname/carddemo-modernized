using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CardDemo.Card.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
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
                    group_id = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_account_projection", x => x.acct_id);
                });

            migrationBuilder.CreateTable(
                name: "card_xref",
                columns: table => new
                {
                    card_num = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    cust_id = table.Column<long>(type: "bigint", nullable: false),
                    acct_id = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_card_xref", x => x.card_num);
                });

            migrationBuilder.CreateTable(
                name: "cards",
                columns: table => new
                {
                    card_num = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    acct_id = table.Column<long>(type: "bigint", nullable: false),
                    cvv_cd = table.Column<short>(type: "smallint", nullable: false),
                    embossed_name = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    expiration_date = table.Column<DateOnly>(type: "date", nullable: false),
                    active_status = table.Column<char>(type: "char(1)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_cards", x => x.card_num);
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
                name: "IX_card_xref_acct_id",
                table: "card_xref",
                column: "acct_id");

            migrationBuilder.CreateIndex(
                name: "IX_card_xref_cust_id",
                table: "card_xref",
                column: "cust_id");

            migrationBuilder.CreateIndex(
                name: "IX_cards_acct_id",
                table: "cards",
                column: "acct_id");

            migrationBuilder.CreateIndex(
                name: "IX_outbox_published_at",
                table: "outbox",
                column: "published_at");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "account_projection");

            migrationBuilder.DropTable(
                name: "card_xref");

            migrationBuilder.DropTable(
                name: "cards");

            migrationBuilder.DropTable(
                name: "inbox");

            migrationBuilder.DropTable(
                name: "outbox");
        }
    }
}
