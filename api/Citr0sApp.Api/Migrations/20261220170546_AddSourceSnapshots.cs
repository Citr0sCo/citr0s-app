using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Citr0sApp.Api.Migrations;

/// <inheritdoc />
public partial class _20261220170546_AddSourceSnapshots : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "source_snapshots",
            columns: table => new
            {
                Key = table.Column<string>(type: "TEXT", maxLength: 128, nullable: false),
                Json = table.Column<string>(type: "TEXT", nullable: false),
                RetrievedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_source_snapshots", x => x.Key);
            });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "source_snapshots");
    }
}
