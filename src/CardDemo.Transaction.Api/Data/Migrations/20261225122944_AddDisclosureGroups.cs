using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CardDemo.Transaction.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddDisclosureGroups : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "disclosure_groups",
                columns: table => new
                {
                    acct_group_id = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    tran_type_cd = table.Column<string>(type: "char(2)", maxLength: 2, nullable: false),
                    tran_cat_cd = table.Column<int>(type: "integer", nullable: false),
                    interest_rate = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_disclosure_groups", x => new { x.acct_group_id, x.tran_type_cd, x.tran_cat_cd });
                    table.ForeignKey(
                        name: "fk_disclosure_groups_tran_categories",
                        columns: x => new { x.tran_type_cd, x.tran_cat_cd },
                        principalTable: "tran_categories",
                        principalColumns: new[] { "type_cd", "cat_cd" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_disclosure_groups_tran_type_cd_tran_cat_cd",
                table: "disclosure_groups",
                columns: new[] { "tran_type_cd", "tran_cat_cd" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "disclosure_groups");
        }
    }
}
