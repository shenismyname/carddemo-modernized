using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CardDemo.Account.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddIdSequences : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateSequence(
                name: "accounts_acct_id_seq");

            migrationBuilder.CreateSequence(
                name: "customers_cust_id_seq");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropSequence(
                name: "accounts_acct_id_seq");

            migrationBuilder.DropSequence(
                name: "customers_cust_id_seq");
        }
    }
}
