using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace JobTrail.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCoverLetterLayout : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CoverLetterLayouts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Settings = table.Column<string>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CoverLetterLayouts", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CoverLetterLayoutFiles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    CoverLetterLayoutId = table.Column<Guid>(type: "TEXT", nullable: false),
                    Slot = table.Column<string>(type: "TEXT", nullable: false),
                    FileName = table.Column<string>(type: "TEXT", nullable: false),
                    StoredPath = table.Column<string>(type: "TEXT", nullable: false),
                    Size = table.Column<long>(type: "INTEGER", nullable: false),
                    UploadedAt = table.Column<long>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CoverLetterLayoutFiles", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CoverLetterLayoutFiles_CoverLetterLayouts_CoverLetterLayoutId",
                        column: x => x.CoverLetterLayoutId,
                        principalTable: "CoverLetterLayouts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CoverLetterLayoutFiles_CoverLetterLayoutId_Slot",
                table: "CoverLetterLayoutFiles",
                columns: new[] { "CoverLetterLayoutId", "Slot" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CoverLetterLayoutFiles");

            migrationBuilder.DropTable(
                name: "CoverLetterLayouts");
        }
    }
}
