using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CardDemo.Reporting.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddBatchJobRunsAndStatementContent : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "html_content",
                table: "statements",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "plain_text_content",
                table: "statements",
                type: "text",
                nullable: true);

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

            migrationBuilder.CreateIndex(
                name: "ux_batch_job_runs_job_name_run_key",
                table: "batch_job_runs",
                columns: new[] { "job_name", "run_key" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "batch_job_runs");

            migrationBuilder.DropColumn(
                name: "html_content",
                table: "statements");

            migrationBuilder.DropColumn(
                name: "plain_text_content",
                table: "statements");
        }
    }
}
