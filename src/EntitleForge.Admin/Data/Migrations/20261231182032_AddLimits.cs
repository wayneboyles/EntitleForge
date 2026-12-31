using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EntitleForge.Admin.Data.Migrations;

/// <inheritdoc />
public partial class _20261231182032_AddLimits : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ProductLimits",
            columns: table => new
            {
                ProductId = table.Column<ushort>(type: "INTEGER", nullable: false),
                Id = table.Column<byte>(type: "INTEGER", nullable: false),
                Key = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                Description = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                DefaultValue = table.Column<long>(type: "INTEGER", nullable: false),
                IsRetired = table.Column<bool>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ProductLimits", x => new { x.ProductId, x.Id });
                table.ForeignKey(
                    name: "FK_ProductLimits_Products_ProductId",
                    column: x => x.ProductId,
                    principalTable: "Products",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "ProductEditionLimits",
            columns: table => new
            {
                ProductId = table.Column<ushort>(type: "INTEGER", nullable: false),
                EditionCode = table.Column<byte>(type: "INTEGER", nullable: false),
                LimitId = table.Column<byte>(type: "INTEGER", nullable: false),
                Value = table.Column<long>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ProductEditionLimits", x => new { x.ProductId, x.EditionCode, x.LimitId });
                table.ForeignKey(
                    name: "FK_ProductEditionLimits_ProductEditions_ProductId_EditionCode",
                    columns: x => new { x.ProductId, x.EditionCode },
                    principalTable: "ProductEditions",
                    principalColumns: new[] { "ProductId", "Code" },
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_ProductEditionLimits_ProductLimits_ProductId_LimitId",
                    columns: x => new { x.ProductId, x.LimitId },
                    principalTable: "ProductLimits",
                    principalColumns: new[] { "ProductId", "Id" },
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_ProductEditionLimits_ProductId_LimitId",
            table: "ProductEditionLimits",
            columns: new[] { "ProductId", "LimitId" });

        migrationBuilder.CreateIndex(
            name: "IX_ProductLimits_ProductId_Key",
            table: "ProductLimits",
            columns: new[] { "ProductId", "Key" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "ProductEditionLimits");

        migrationBuilder.DropTable(
            name: "ProductLimits");
    }
}
