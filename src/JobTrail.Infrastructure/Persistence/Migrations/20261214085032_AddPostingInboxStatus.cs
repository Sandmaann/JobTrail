using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JobTrail.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPostingInboxStatus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ExternalId",
                table: "Sightings",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Score",
                table: "JobPostings",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ScoreGaps",
                table: "JobPostings",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ScoreReasoning",
                table: "JobPostings",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "ScoredAt",
                table: "JobPostings",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Status",
                table: "JobPostings",
                type: "TEXT",
                nullable: false,
                // Postings that exist before the worker are all entered, captured or imported by hand.
                defaultValue: "Interesting");

            migrationBuilder.CreateIndex(
                name: "IX_Sightings_Source_ExternalId",
                table: "Sightings",
                columns: new[] { "Source", "ExternalId" },
                unique: true,
                filter: "ExternalId IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_JobPostings_Status",
                table: "JobPostings",
                column: "Status");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Sightings_Source_ExternalId",
                table: "Sightings");

            migrationBuilder.DropIndex(
                name: "IX_JobPostings_Status",
                table: "JobPostings");

            migrationBuilder.DropColumn(
                name: "ExternalId",
                table: "Sightings");

            migrationBuilder.DropColumn(
                name: "Score",
                table: "JobPostings");

            migrationBuilder.DropColumn(
                name: "ScoreGaps",
                table: "JobPostings");

            migrationBuilder.DropColumn(
                name: "ScoreReasoning",
                table: "JobPostings");

            migrationBuilder.DropColumn(
                name: "ScoredAt",
                table: "JobPostings");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "JobPostings");
        }
    }
}
