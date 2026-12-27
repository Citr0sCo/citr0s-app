using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Citr0sApp.Api.Migrations;

/// <inheritdoc />
public partial class _20261220111327_AddAchievementUnlocks : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "achievement_syncs",
            columns: table => new
            {
                Platform = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                TitleId = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                Marker = table.Column<string>(type: "TEXT", nullable: false),
                SyncedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                RetryAfter = table.Column<DateTime>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_achievement_syncs", x => new { x.Platform, x.TitleId });
            });

        migrationBuilder.CreateTable(
            name: "achievement_unlocks",
            columns: table => new
            {
                Id = table.Column<long>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Platform = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                TitleId = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                TitleName = table.Column<string>(type: "TEXT", nullable: false),
                AchievementId = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                Name = table.Column<string>(type: "TEXT", nullable: true),
                IconUrl = table.Column<string>(type: "TEXT", nullable: true),
                UnlockedAt = table.Column<DateTime>(type: "TEXT", nullable: false),
                RarityPercent = table.Column<double>(type: "REAL", nullable: true),
                TrophyType = table.Column<string>(type: "TEXT", nullable: true),
                Gamerscore = table.Column<int>(type: "INTEGER", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_achievement_unlocks", x => x.Id);
            });

        migrationBuilder.CreateIndex(
            name: "IX_achievement_unlocks_Platform_TitleId_AchievementId",
            table: "achievement_unlocks",
            columns: new[] { "Platform", "TitleId", "AchievementId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_achievement_unlocks_UnlockedAt",
            table: "achievement_unlocks",
            column: "UnlockedAt");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "achievement_syncs");

        migrationBuilder.DropTable(
            name: "achievement_unlocks");
    }
}
