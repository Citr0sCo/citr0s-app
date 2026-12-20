using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Citr0sApp.Api.Migrations;

/// <inheritdoc />
public partial class _20261220125409_AddCommunityStats : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "CommunityAverageMinutes",
            table: "game_titles",
            type: "INTEGER",
            nullable: true);

        migrationBuilder.AddColumn<DateTime>(
            name: "CommunityCheckedAt",
            table: "game_titles",
            type: "TEXT",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "CommunityMedianMinutes",
            table: "game_titles",
            type: "INTEGER",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "AchievementCount",
            table: "achievement_syncs",
            type: "INTEGER",
            nullable: true);

        migrationBuilder.AddColumn<double>(
            name: "AverageCompletion",
            table: "achievement_syncs",
            type: "REAL",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "TitleName",
            table: "achievement_syncs",
            type: "TEXT",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "UnlockedCount",
            table: "achievement_syncs",
            type: "INTEGER",
            nullable: true);

        // Read every title's set again, so its size and the average player's completion are filled in.
        migrationBuilder.Sql("UPDATE achievement_syncs SET Marker = '';");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "CommunityAverageMinutes",
            table: "game_titles");

        migrationBuilder.DropColumn(
            name: "CommunityCheckedAt",
            table: "game_titles");

        migrationBuilder.DropColumn(
            name: "CommunityMedianMinutes",
            table: "game_titles");

        migrationBuilder.DropColumn(
            name: "AchievementCount",
            table: "achievement_syncs");

        migrationBuilder.DropColumn(
            name: "AverageCompletion",
            table: "achievement_syncs");

        migrationBuilder.DropColumn(
            name: "TitleName",
            table: "achievement_syncs");

        migrationBuilder.DropColumn(
            name: "UnlockedCount",
            table: "achievement_syncs");
    }
}
