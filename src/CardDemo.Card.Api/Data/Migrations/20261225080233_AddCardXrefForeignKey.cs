using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CardDemo.Card.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddCardXrefForeignKey : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddForeignKey(
                name: "FK_card_xref_cards_card_num",
                table: "card_xref",
                column: "card_num",
                principalTable: "cards",
                principalColumn: "card_num",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_card_xref_cards_card_num",
                table: "card_xref");
        }
    }
}
