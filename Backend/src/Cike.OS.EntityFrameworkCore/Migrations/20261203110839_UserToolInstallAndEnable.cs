using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Cike.OS.EntityFrameworkCore.Migrations
{
    /// <inheritdoc />
    public partial class UserToolInstallAndEnable : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "UserToolPackages",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false),
                    TenantId = table.Column<long>(type: "bigint", nullable: false),
                    UserId = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ToolPackageId = table.Column<long>(type: "bigint", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false, comment: "CreatedAt"),
                    CreatedBy = table.Column<long>(type: "bigint", nullable: false, comment: "CreatedBy"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    UpdatedBy = table.Column<long>(type: "bigint", nullable: false, comment: "UpdatedBy"),
                    IsDeleted = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserToolPackages", x => x.Id);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "UserTools",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false),
                    TenantId = table.Column<long>(type: "bigint", nullable: false),
                    UserId = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    UserToolPackageId = table.Column<long>(type: "bigint", nullable: false),
                    ToolId = table.Column<long>(type: "bigint", nullable: false),
                    Enabled = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    Values = table.Column<string>(type: "json", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false, comment: "CreatedAt"),
                    CreatedBy = table.Column<long>(type: "bigint", nullable: false, comment: "CreatedBy"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    UpdatedBy = table.Column<long>(type: "bigint", nullable: false, comment: "UpdatedBy"),
                    IsDeleted = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserTools", x => x.Id);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_UserToolPackages_CreatedBy",
                table: "UserToolPackages",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_UserToolPackages_IsDeleted",
                table: "UserToolPackages",
                column: "IsDeleted");

            migrationBuilder.CreateIndex(
                name: "IX_UserToolPackages_TenantId",
                table: "UserToolPackages",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_UserToolPackages_TenantId_UserId_ToolPackageId",
                table: "UserToolPackages",
                columns: new[] { "TenantId", "UserId", "ToolPackageId" });

            migrationBuilder.CreateIndex(
                name: "IX_UserToolPackages_ToolPackageId",
                table: "UserToolPackages",
                column: "ToolPackageId");

            migrationBuilder.CreateIndex(
                name: "IX_UserToolPackages_UpdatedBy",
                table: "UserToolPackages",
                column: "UpdatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_UserTools_CreatedBy",
                table: "UserTools",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_UserTools_IsDeleted",
                table: "UserTools",
                column: "IsDeleted");

            migrationBuilder.CreateIndex(
                name: "IX_UserTools_TenantId",
                table: "UserTools",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_UserTools_TenantId_UserId_ToolId",
                table: "UserTools",
                columns: new[] { "TenantId", "UserId", "ToolId" });

            migrationBuilder.CreateIndex(
                name: "IX_UserTools_ToolId",
                table: "UserTools",
                column: "ToolId");

            migrationBuilder.CreateIndex(
                name: "IX_UserTools_UpdatedBy",
                table: "UserTools",
                column: "UpdatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_UserTools_UserToolPackageId",
                table: "UserTools",
                column: "UserToolPackageId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "UserToolPackages");

            migrationBuilder.DropTable(
                name: "UserTools");
        }
    }
}
