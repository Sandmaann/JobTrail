using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JobTrail.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSalaryEstimate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "EstimatedSalaryMax",
                table: "JobPostings",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "EstimatedSalaryMin",
                table: "JobPostings",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SalaryEstimateReasoning",
                table: "JobPostings",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SalaryEstimateSources",
                table: "JobPostings",
                type: "TEXT",
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.AddColumn<long>(
                name: "SalaryEstimatedAt",
                table: "JobPostings",
                type: "INTEGER",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "EstimatedSalaryMax",
                table: "JobPostings");

            migrationBuilder.DropColumn(
                name: "EstimatedSalaryMin",
                table: "JobPostings");

            migrationBuilder.DropColumn(
                name: "SalaryEstimateReasoning",
                table: "JobPostings");

            migrationBuilder.DropColumn(
                name: "SalaryEstimateSources",
                table: "JobPostings");

            migrationBuilder.DropColumn(
                name: "SalaryEstimatedAt",
                table: "JobPostings");
        }
    }
}
