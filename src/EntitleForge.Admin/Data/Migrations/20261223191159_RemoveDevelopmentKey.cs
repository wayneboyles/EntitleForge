using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EntitleForge.Admin.Data.Migrations;

/// <inheritdoc />
public partial class _20261223191159_RemoveDevelopmentKey : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "IsDevelopmentKey",
            table: "SigningKeys");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "IsDevelopmentKey",
            table: "SigningKeys",
            type: "INTEGER",
            nullable: false,
            defaultValue: false);
    }
}
