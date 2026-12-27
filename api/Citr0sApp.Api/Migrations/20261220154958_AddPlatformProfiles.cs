using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Citr0sApp.Api.Migrations;

/// <inheritdoc />
public partial class _20261220154958_AddPlatformProfiles : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "platform_profiles",
            columns: table => new
            {
                Platform = table.Column<string>(type: "TEXT", maxLength: 16, nullable: false),
                Name = table.Column<string>(type: "TEXT", nullable: false),
                Url = table.Column<string>(type: "TEXT", nullable: false),
                AvatarUrl = table.Column<string>(type: "TEXT", nullable: true),
                Gamerscore = table.Column<int>(type: "INTEGER", nullable: true),
                UpdatedAt = table.Column<DateTime>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_platform_profiles", x => x.Platform);
            });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "platform_profiles");
    }
}
