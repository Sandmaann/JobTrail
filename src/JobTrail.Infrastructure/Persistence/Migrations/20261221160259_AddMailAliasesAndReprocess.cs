using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JobTrail.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddMailAliasesAndReprocess : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AliasDomains",
                table: "MailSettings",
                type: "TEXT",
                nullable: false,
                // existing settings get the default alias domains (MailSettings.DefaultAliasDomains)
                defaultValue: "[\"passmail.net\",\"passmail.com\",\"passinbox.com\",\"passfwd.com\"]");

            migrationBuilder.AddColumn<long>(
                name: "ReprocessRequestedAt",
                table: "MailSettings",
                type: "INTEGER",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AliasDomains",
                table: "MailSettings");

            migrationBuilder.DropColumn(
                name: "ReprocessRequestedAt",
                table: "MailSettings");
        }
    }
}
