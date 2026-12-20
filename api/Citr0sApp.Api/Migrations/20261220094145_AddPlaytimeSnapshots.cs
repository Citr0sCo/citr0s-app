using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Citr0sApp.Api.Migrations;

/// <inheritdoc />
public partial class _20261220094145_AddPlaytimeSnapshots : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "playtime_snapshots",
            columns: table => new
            {
                Id = table.Column<long>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Platform = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                TitleId = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                Title = table.Column<string>(type: "TEXT", nullable: false),
                ImageUrl = table.Column<string>(type: "TEXT", nullable: true),
                LifetimeMinutes = table.Column<int>(type: "INTEGER", nullable: true),
                LastPlayedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                CapturedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_playtime_snapshots", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_playtime_snapshots_Platform_TitleId_CapturedAt",
            table: "playtime_snapshots",
            columns: new[] { "Platform", "TitleId", "CapturedAt" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "playtime_snapshots");
    }
}
