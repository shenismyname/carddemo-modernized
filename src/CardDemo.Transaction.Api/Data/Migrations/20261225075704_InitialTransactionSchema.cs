using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CardDemo.Transaction.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialTransactionSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateSequence(
                name: "transactions_tran_id_seq");

            migrationBuilder.CreateTable(
                name: "card_projection",
                columns: table => new
                {
                    card_num = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    acct_id = table.Column<long>(type: "bigint", nullable: false),
                    cust_id = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_card_projection", x => x.card_num);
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
                name: "tran_cat_bal",
                columns: table => new
                {
                    acct_id = table.Column<long>(type: "bigint", nullable: false),
                    type_cd = table.Column<string>(type: "char(2)", maxLength: 2, nullable: false),
                    cat_cd = table.Column<int>(type: "integer", nullable: false),
                    balance = table.Column<decimal>(type: "numeric(11,2)", precision: 11, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tran_cat_bal", x => new { x.acct_id, x.type_cd, x.cat_cd });
                });

            migrationBuilder.CreateTable(
                name: "tran_types",
                columns: table => new
                {
                    type_cd = table.Column<string>(type: "char(2)", maxLength: 2, nullable: false),
                    description = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tran_types", x => x.type_cd);
                });

            migrationBuilder.CreateTable(
                name: "transactions",
                columns: table => new
                {
                    tran_id = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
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
                    proc_ts = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_transactions", x => x.tran_id);
                });

            migrationBuilder.CreateTable(
                name: "tran_categories",
                columns: table => new
                {
                    type_cd = table.Column<string>(type: "char(2)", maxLength: 2, nullable: false),
                    cat_cd = table.Column<int>(type: "integer", nullable: false),
                    description = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tran_categories", x => new { x.type_cd, x.cat_cd });
                    table.ForeignKey(
                        name: "fk_tran_categories_tran_types_type_cd",
                        column: x => x.type_cd,
                        principalTable: "tran_types",
                        principalColumn: "type_cd",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_card_projection_acct_id",
                table: "card_projection",
                column: "acct_id");

            migrationBuilder.CreateIndex(
                name: "IX_outbox_published_at",
                table: "outbox",
                column: "published_at");

            migrationBuilder.CreateIndex(
                name: "ix_transactions_card_num",
                table: "transactions",
                column: "card_num");

            migrationBuilder.CreateIndex(
                name: "ix_transactions_orig_ts",
                table: "transactions",
                column: "orig_ts");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "card_projection");

            migrationBuilder.DropTable(
                name: "inbox");

            migrationBuilder.DropTable(
                name: "outbox");

            migrationBuilder.DropTable(
                name: "tran_cat_bal");

            migrationBuilder.DropTable(
                name: "tran_categories");

            migrationBuilder.DropTable(
                name: "transactions");

            migrationBuilder.DropTable(
                name: "tran_types");

            migrationBuilder.DropSequence(
                name: "transactions_tran_id_seq");
        }
    }
}
