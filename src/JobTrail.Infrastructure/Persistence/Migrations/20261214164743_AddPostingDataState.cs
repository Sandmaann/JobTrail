using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JobTrail.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPostingDataState : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DataNote",
                table: "JobPostings",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DataState",
                table: "JobPostings",
                type: "TEXT",
                nullable: false,
                // Existing postings came with their full text, or were entered by hand.
                defaultValue: "NotRequired");

            migrationBuilder.AddColumn<long>(
                name: "ResearchedAt",
                table: "JobPostings",
                type: "INTEGER",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DataNote",
                table: "JobPostings");

            migrationBuilder.DropColumn(
                name: "DataState",
                table: "JobPostings");

            migrationBuilder.DropColumn(
                name: "ResearchedAt",
                table: "JobPostings");
        }
    }
}
