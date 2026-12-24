using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EntitleForge.Admin.Data.Migrations;

/// <inheritdoc />
public partial class _20261220194950_InitialMigration : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ApiClients",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                KeyPrefix = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                KeyHash = table.Column<byte[]>(type: "BLOB", nullable: false),
                Scopes = table.Column<int>(type: "INTEGER", nullable: false),
                AllProducts = table.Column<bool>(type: "INTEGER", nullable: false),
                ProductIds = table.Column<string>(type: "TEXT", nullable: false),
                AllowedNetworks = table.Column<string>(type: "TEXT", nullable: false),
                Notes = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                CreatedUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                CreatedBy = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                LastUsedUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                LastUsedFrom = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                ExpiresUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                RevokedUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                RevokedBy = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ApiClients", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "AspNetRoles",
            columns: table => new
            {
                Id = table.Column<string>(type: "TEXT", nullable: false),
                Name = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                NormalizedName = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                ConcurrencyStamp = table.Column<string>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetRoles", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "AspNetUsers",
            columns: table => new
            {
                Id = table.Column<string>(type: "TEXT", nullable: false),
                DisplayName = table.Column<string>(type: "TEXT", maxLength: 100, nullable: true),
                CreatedUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                LastSignInUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                UserName = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                NormalizedUserName = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                Email = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                NormalizedEmail = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                EmailConfirmed = table.Column<bool>(type: "INTEGER", nullable: false),
                PasswordHash = table.Column<string>(type: "TEXT", nullable: true),
                SecurityStamp = table.Column<string>(type: "TEXT", nullable: true),
                ConcurrencyStamp = table.Column<string>(type: "TEXT", nullable: true),
                PhoneNumber = table.Column<string>(type: "TEXT", nullable: true),
                PhoneNumberConfirmed = table.Column<bool>(type: "INTEGER", nullable: false),
                TwoFactorEnabled = table.Column<bool>(type: "INTEGER", nullable: false),
                LockoutEnd = table.Column<DateTimeOffset>(type: "TEXT", nullable: true),
                LockoutEnabled = table.Column<bool>(type: "INTEGER", nullable: false),
                AccessFailedCount = table.Column<int>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetUsers", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Customers",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Name = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                Email = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                Notes = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: true),
                CreatedUtc = table.Column<DateTime>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Customers", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "PortalActivity",
            columns: table => new
            {
                Id = table.Column<long>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                TimeUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                Kind = table.Column<int>(type: "INTEGER", nullable: false),
                Email = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                LicenseId = table.Column<Guid>(type: "TEXT", nullable: true),
                IpAddress = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                UserAgent = table.Column<string>(type: "TEXT", maxLength: 300, nullable: true),
                Detail = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PortalActivity", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "PortalSignInCodes",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                Email = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                CodeHash = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                Salt = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                LinkTokenHash = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                CreatedUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                ExpiresUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                Attempts = table.Column<int>(type: "INTEGER", nullable: false),
                UsedUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                RequestedFrom = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PortalSignInCodes", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Products",
            columns: table => new
            {
                Id = table.Column<ushort>(type: "INTEGER", nullable: false),
                Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                Code = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                Description = table.Column<string>(type: "TEXT", maxLength: 1000, nullable: true),
                ClientNamespace = table.Column<string>(type: "TEXT", maxLength: 200, nullable: false),
                CreatedUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                IsArchived = table.Column<bool>(type: "INTEGER", nullable: false),
                OnlineCheckEnabled = table.Column<bool>(type: "INTEGER", nullable: false),
                OnlineCheckIntervalHours = table.Column<int>(type: "INTEGER", nullable: false),
                OnlineCheckGraceDays = table.Column<int>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Products", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "AspNetRoleClaims",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                RoleId = table.Column<string>(type: "TEXT", nullable: false),
                ClaimType = table.Column<string>(type: "TEXT", nullable: true),
                ClaimValue = table.Column<string>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetRoleClaims", x => x.Id);
                table.ForeignKey(
                    name: "FK_AspNetRoleClaims_AspNetRoles_RoleId",
                    column: x => x.RoleId,
                    principalTable: "AspNetRoles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AspNetUserClaims",
            columns: table => new
            {
                Id = table.Column<int>(type: "INTEGER", nullable: false)
                    .Annotation("Sqlite:Autoincrement", true),
                UserId = table.Column<string>(type: "TEXT", nullable: false),
                ClaimType = table.Column<string>(type: "TEXT", nullable: true),
                ClaimValue = table.Column<string>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetUserClaims", x => x.Id);
                table.ForeignKey(
                    name: "FK_AspNetUserClaims_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AspNetUserLogins",
            columns: table => new
            {
                LoginProvider = table.Column<string>(type: "TEXT", nullable: false),
                ProviderKey = table.Column<string>(type: "TEXT", nullable: false),
                ProviderDisplayName = table.Column<string>(type: "TEXT", nullable: true),
                UserId = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetUserLogins", x => new { x.LoginProvider, x.ProviderKey });
                table.ForeignKey(
                    name: "FK_AspNetUserLogins_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AspNetUserRoles",
            columns: table => new
            {
                UserId = table.Column<string>(type: "TEXT", nullable: false),
                RoleId = table.Column<string>(type: "TEXT", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetUserRoles", x => new { x.UserId, x.RoleId });
                table.ForeignKey(
                    name: "FK_AspNetUserRoles_AspNetRoles_RoleId",
                    column: x => x.RoleId,
                    principalTable: "AspNetRoles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_AspNetUserRoles_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AspNetUserTokens",
            columns: table => new
            {
                UserId = table.Column<string>(type: "TEXT", nullable: false),
                LoginProvider = table.Column<string>(type: "TEXT", nullable: false),
                Name = table.Column<string>(type: "TEXT", nullable: false),
                Value = table.Column<string>(type: "TEXT", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetUserTokens", x => new { x.UserId, x.LoginProvider, x.Name });
                table.ForeignKey(
                    name: "FK_AspNetUserTokens_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Licenses",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "TEXT", nullable: false),
                ProductId = table.Column<ushort>(type: "INTEGER", nullable: false),
                CustomerId = table.Column<int>(type: "INTEGER", nullable: false),
                SigningKeyId = table.Column<byte>(type: "INTEGER", nullable: false),
                EditionCode = table.Column<byte>(type: "INTEGER", nullable: false),
                Features = table.Column<long>(type: "INTEGER", nullable: false),
                MachineId = table.Column<string>(type: "TEXT", maxLength: 32, nullable: true),
                CustomerRegistersMachine = table.Column<bool>(type: "INTEGER", nullable: false),
                MachineChanges = table.Column<int>(type: "INTEGER", nullable: false),
                MachineRegisteredUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                MachineRegisteredBy = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                IssuedUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                ExpiresUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                Key = table.Column<string>(type: "TEXT", nullable: false),
                ExternalReference = table.Column<string>(type: "TEXT", maxLength: 200, nullable: true),
                IssuedBy = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                RevokedUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                RevokedReason = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                RevokedBy = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                Notes = table.Column<string>(type: "TEXT", maxLength: 2000, nullable: true),
                OfflineOnly = table.Column<bool>(type: "INTEGER", nullable: false),
                LastCheckUtc = table.Column<DateTime>(type: "TEXT", nullable: true),
                LastCheckIp = table.Column<string>(type: "TEXT", maxLength: 64, nullable: true),
                LastCheckMachineId = table.Column<string>(type: "TEXT", maxLength: 32, nullable: true),
                LastCheckVerdict = table.Column<string>(type: "TEXT", maxLength: 20, nullable: true),
                CheckCount = table.Column<int>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Licenses", x => x.Id);
                table.ForeignKey(
                    name: "FK_Licenses_Customers_CustomerId",
                    column: x => x.CustomerId,
                    principalTable: "Customers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Licenses_Products_ProductId",
                    column: x => x.ProductId,
                    principalTable: "Products",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ProductEditions",
            columns: table => new
            {
                ProductId = table.Column<ushort>(type: "INTEGER", nullable: false),
                Code = table.Column<byte>(type: "INTEGER", nullable: false),
                Name = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                IncludesAllFeatures = table.Column<bool>(type: "INTEGER", nullable: false),
                FeatureMask = table.Column<long>(type: "INTEGER", nullable: false),
                IsRetired = table.Column<bool>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ProductEditions", x => new { x.ProductId, x.Code });
                table.ForeignKey(
                    name: "FK_ProductEditions_Products_ProductId",
                    column: x => x.ProductId,
                    principalTable: "Products",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "ProductFeatures",
            columns: table => new
            {
                ProductId = table.Column<ushort>(type: "INTEGER", nullable: false),
                Bit = table.Column<byte>(type: "INTEGER", nullable: false),
                Key = table.Column<string>(type: "TEXT", maxLength: 50, nullable: false),
                Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                Description = table.Column<string>(type: "TEXT", maxLength: 500, nullable: true),
                IsRetired = table.Column<bool>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ProductFeatures", x => new { x.ProductId, x.Bit });
                table.ForeignKey(
                    name: "FK_ProductFeatures_Products_ProductId",
                    column: x => x.ProductId,
                    principalTable: "Products",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "SigningKeys",
            columns: table => new
            {
                ProductId = table.Column<ushort>(type: "INTEGER", nullable: false),
                Id = table.Column<byte>(type: "INTEGER", nullable: false),
                Name = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                PublicKey = table.Column<byte[]>(type: "BLOB", nullable: false),
                ProtectedPrivateKey = table.Column<byte[]>(type: "BLOB", nullable: false),
                CreatedUtc = table.Column<DateTime>(type: "TEXT", nullable: false),
                IsActive = table.Column<bool>(type: "INTEGER", nullable: false),
                IsTrusted = table.Column<bool>(type: "INTEGER", nullable: false),
                IsDevelopmentKey = table.Column<bool>(type: "INTEGER", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SigningKeys", x => new { x.ProductId, x.Id });
                table.ForeignKey(
                    name: "FK_SigningKeys_Products_ProductId",
                    column: x => x.ProductId,
                    principalTable: "Products",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_ApiClients_KeyPrefix",
            table: "ApiClients",
            column: "KeyPrefix",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_AspNetRoleClaims_RoleId",
            table: "AspNetRoleClaims",
            column: "RoleId");

        migrationBuilder.CreateIndex(
            name: "RoleNameIndex",
            table: "AspNetRoles",
            column: "NormalizedName",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_AspNetUserClaims_UserId",
            table: "AspNetUserClaims",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_AspNetUserLogins_UserId",
            table: "AspNetUserLogins",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_AspNetUserRoles_RoleId",
            table: "AspNetUserRoles",
            column: "RoleId");

        migrationBuilder.CreateIndex(
            name: "EmailIndex",
            table: "AspNetUsers",
            column: "NormalizedEmail");

        migrationBuilder.CreateIndex(
            name: "UserNameIndex",
            table: "AspNetUsers",
            column: "NormalizedUserName",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Customers_Name",
            table: "Customers",
            column: "Name");

        migrationBuilder.CreateIndex(
            name: "IX_Licenses_CustomerId",
            table: "Licenses",
            column: "CustomerId");

        migrationBuilder.CreateIndex(
            name: "IX_Licenses_ExternalReference",
            table: "Licenses",
            column: "ExternalReference",
            unique: true,
            filter: "ExternalReference IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_Licenses_IssuedUtc",
            table: "Licenses",
            column: "IssuedUtc");

        migrationBuilder.CreateIndex(
            name: "IX_Licenses_MachineId",
            table: "Licenses",
            column: "MachineId");

        migrationBuilder.CreateIndex(
            name: "IX_Licenses_ProductId_IssuedUtc",
            table: "Licenses",
            columns: new[] { "ProductId", "IssuedUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_PortalActivity_Email_TimeUtc",
            table: "PortalActivity",
            columns: new[] { "Email", "TimeUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_PortalActivity_TimeUtc",
            table: "PortalActivity",
            column: "TimeUtc");

        migrationBuilder.CreateIndex(
            name: "IX_PortalSignInCodes_Email_CreatedUtc",
            table: "PortalSignInCodes",
            columns: new[] { "Email", "CreatedUtc" });

        migrationBuilder.CreateIndex(
            name: "IX_PortalSignInCodes_LinkTokenHash",
            table: "PortalSignInCodes",
            column: "LinkTokenHash",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ProductFeatures_ProductId_Key",
            table: "ProductFeatures",
            columns: new[] { "ProductId", "Key" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Products_Code",
            table: "Products",
            column: "Code",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Products_Name",
            table: "Products",
            column: "Name");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "ApiClients");

        migrationBuilder.DropTable(
            name: "AspNetRoleClaims");

        migrationBuilder.DropTable(
            name: "AspNetUserClaims");

        migrationBuilder.DropTable(
            name: "AspNetUserLogins");

        migrationBuilder.DropTable(
            name: "AspNetUserRoles");

        migrationBuilder.DropTable(
            name: "AspNetUserTokens");

        migrationBuilder.DropTable(
            name: "Licenses");

        migrationBuilder.DropTable(
            name: "PortalActivity");

        migrationBuilder.DropTable(
            name: "PortalSignInCodes");

        migrationBuilder.DropTable(
            name: "ProductEditions");

        migrationBuilder.DropTable(
            name: "ProductFeatures");

        migrationBuilder.DropTable(
            name: "SigningKeys");

        migrationBuilder.DropTable(
            name: "AspNetRoles");

        migrationBuilder.DropTable(
            name: "AspNetUsers");

        migrationBuilder.DropTable(
            name: "Customers");

        migrationBuilder.DropTable(
            name: "Products");
    }
}
