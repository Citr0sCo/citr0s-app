using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Citr0sApp.Api.Migrations;

/// <inheritdoc />
public partial class _20261221132820_AddIgdbDetails : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTime>(
            name: "IgdbCheckedAt",
            table: "game_titles",
            type: "TEXT",
            nullable: true);

        migrationBuilder.AddColumn<long>(
            name: "IgdbId",
            table: "game_titles",
            type: "INTEGER",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "IgdbRating",
            table: "game_titles",
            type: "INTEGER",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "IgdbRatingCount",
            table: "game_titles",
            type: "INTEGER",
            nullable: true);

        migrationBuilder.AddColumn<DateOnly>(
            name: "ReleaseDate",
            table: "game_titles",
            type: "TEXT",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "TimeToBeatCompletionistMinutes",
            table: "game_titles",
            type: "INTEGER",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "TimeToBeatExtrasMinutes",
            table: "game_titles",
            type: "INTEGER",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "TimeToBeatMainMinutes",
            table: "game_titles",
            type: "INTEGER",
            nullable: true);

        migrationBuilder.AddColumn<int>(
            name: "TimeToBeatSubmissions",
            table: "game_titles",
            type: "INTEGER",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "IgdbCheckedAt",
            table: "game_titles");

        migrationBuilder.DropColumn(
            name: "IgdbId",
            table: "game_titles");

        migrationBuilder.DropColumn(
            name: "IgdbRating",
            table: "game_titles");

        migrationBuilder.DropColumn(
            name: "IgdbRatingCount",
            table: "game_titles");

        migrationBuilder.DropColumn(
            name: "ReleaseDate",
            table: "game_titles");

        migrationBuilder.DropColumn(
            name: "TimeToBeatCompletionistMinutes",
            table: "game_titles");

        migrationBuilder.DropColumn(
            name: "TimeToBeatExtrasMinutes",
            table: "game_titles");

        migrationBuilder.DropColumn(
            name: "TimeToBeatMainMinutes",
            table: "game_titles");

        migrationBuilder.DropColumn(
            name: "TimeToBeatSubmissions",
            table: "game_titles");
    }
}
