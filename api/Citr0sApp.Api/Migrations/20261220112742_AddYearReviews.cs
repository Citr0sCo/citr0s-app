using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Citr0sApp.Api.Migrations;

/// <inheritdoc />
public partial class _20261220112742_AddYearReviews : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "year_reviews",
            columns: table => new
            {
                Year = table.Column<int>(type: "INTEGER", nullable: false),
                Json = table.Column<string>(type: "TEXT", nullable: false),
                GeneratedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_year_reviews", x => x.Year);
            });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "year_reviews");
    }
}
