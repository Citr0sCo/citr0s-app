using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Citr0sApp.Api.Migrations;

/// <inheritdoc />
public partial class _20261220110039_AddYearReviewData : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "game_titles",
            columns: table => new
            {
                Platform = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                TitleId = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                Title = table.Column<string>(type: "TEXT", nullable: false),
                ImageUrl = table.Column<string>(type: "TEXT", nullable: true),
                Genres = table.Column<string>(type: "TEXT", nullable: true),
                GenresCheckedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                FirstSeenAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                LastSeenAt = table.Column<DateTime>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_game_titles", x => new { x.Platform, x.TitleId });
            });

        migrationBuilder.CreateTable(
            name: "playtime_hours",
            columns: table => new
            {
                Id = table.Column<long>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Platform = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                TitleId = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                HourStart = table.Column<DateTime>(type: "TEXT", nullable: false),
                Minutes = table.Column<double>(type: "REAL", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_playtime_hours", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_playtime_hours_HourStart",
            table: "playtime_hours",
            column: "HourStart");

        migrationBuilder.CreateIndex(
            name: "IX_playtime_hours_Platform_TitleId_HourStart",
            table: "playtime_hours",
            columns: new[] { "Platform", "TitleId", "HourStart" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "game_titles");

        migrationBuilder.DropTable(
            name: "playtime_hours");
    }
}
