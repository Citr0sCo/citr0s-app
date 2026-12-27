using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Citr0sApp.Api.Migrations;

/// <inheritdoc />
public partial class _20261221074821_AddNintendoPlayDays : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "nintendo_play_days",
            columns: table => new
            {
                TitleId = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                Date = table.Column<DateOnly>(type: "TEXT", nullable: false),
                Minutes = table.Column<int>(type: "INTEGER", nullable: false),
                UtcOffsetSeconds = table.Column<int>(type: "INTEGER", nullable: false),
                LastIncreasedAt = table.Column<DateTime>(type: "TEXT", nullable: true),
                Title = table.Column<string>(type: "TEXT", nullable: false),
                ImageUrl = table.Column<string>(type: "TEXT", nullable: true),
                SmallImageUrl = table.Column<string>(type: "TEXT", nullable: true),
                StoreUrl = table.Column<string>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_nintendo_play_days", x => new { x.TitleId, x.Date });
            });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "nintendo_play_days");
    }
}
