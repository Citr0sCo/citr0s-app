using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Citr0sApp.Api.Migrations;

/// <inheritdoc />
public partial class _20261220120733_AddTitleArtAndPlayYears : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "ArtUrl",
            table: "game_titles",
            type: "TEXT",
            nullable: true);

        migrationBuilder.CreateTable(
            name: "title_play_years",
            columns: table => new
            {
                Platform = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                TitleId = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                Year = table.Column<int>(type: "INTEGER", nullable: false),
                LastPlayedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_title_play_years", x => new { x.Platform, x.TitleId, x.Year });
            });

        migrationBuilder.CreateIndex(
            name: "IX_title_play_years_Year",
            table: "title_play_years",
            column: "Year");

        // Xbox artwork comes from the same store lookup as genres: look known Xbox titles up again.
        migrationBuilder.Sql("UPDATE game_titles SET GenresCheckedAt = NULL WHERE Platform = 'xbox';");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "title_play_years");

        migrationBuilder.DropColumn(
            name: "ArtUrl",
            table: "game_titles");
    }
}
