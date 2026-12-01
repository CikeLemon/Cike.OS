using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Cike.OS.EntityFrameworkCore.Migrations
{
    /// <inheritdoc />
    public partial class AgentToolConfiguration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "UserToolConfigurations");

            migrationBuilder.CreateTable(
                name: "AgentToolConfigurations",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false),
                    TenantId = table.Column<long>(type: "bigint", nullable: false),
                    AgentId = table.Column<long>(type: "bigint", nullable: false),
                    ToolId = table.Column<long>(type: "bigint", nullable: false),
                    Values = table.Column<string>(type: "json", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false, comment: "CreatedAt"),
                    CreatedBy = table.Column<long>(type: "bigint", nullable: false, comment: "CreatedBy"),
                    UpdatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    UpdatedBy = table.Column<long>(type: "bigint", nullable: false, comment: "UpdatedBy"),
                    IsDeleted = table.Column<bool>(type: "tinyint(1)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AgentToolConfigurations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AgentToolConfigurations_Agents_AgentId",
                        column: x => x.AgentId,
                        principalTable: "Agents",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_AgentToolConfigurations_AgentId",
                table: "AgentToolConfigurations",
                column: "AgentId");

            migrationBuilder.CreateIndex(
                name: "IX_AgentToolConfigurations_AgentId_ToolId",
                table: "AgentToolConfigurations",
                columns: new[] { "AgentId", "ToolId" });

            migrationBuilder.CreateIndex(
                name: "IX_AgentToolConfigurations_CreatedBy",
                table: "AgentToolConfigurations",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_AgentToolConfigurations_IsDeleted",
                table: "AgentToolConfigurations",
                column: "IsDeleted");

            migrationBuilder.CreateIndex(
                name: "IX_AgentToolConfigurations_TenantId",
                table: "AgentToolConfigurations",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_AgentToolConfigurations_UpdatedBy",
                table: "AgentToolConfigurations",
                column: "UpdatedBy");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AgentToolConfigurations");

            migrationBuilder.CreateTable(
                name: "UserToolConfigurations",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false),
                    ConcurrencyStamp = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false, comment: "CreatedAt"),
                    CreatedBy = table.Column<long>(type: "bigint", nullable: false, comment: "CreatedBy"),
                    IsDeleted = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    TenantId = table.Column<long>(type: "bigint", nullable: false),
                    ToolId = table.Column<long>(type: "bigint", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    UpdatedBy = table.Column<long>(type: "bigint", nullable: false, comment: "UpdatedBy"),
                    UserId = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Values = table.Column<string>(type: "json", nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserToolConfigurations", x => x.Id);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_UserToolConfigurations_CreatedBy",
                table: "UserToolConfigurations",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_UserToolConfigurations_IsDeleted",
                table: "UserToolConfigurations",
                column: "IsDeleted");

            migrationBuilder.CreateIndex(
                name: "IX_UserToolConfigurations_TenantId",
                table: "UserToolConfigurations",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_UserToolConfigurations_TenantId_UserId_ToolId",
                table: "UserToolConfigurations",
                columns: new[] { "TenantId", "UserId", "ToolId" });

            migrationBuilder.CreateIndex(
                name: "IX_UserToolConfigurations_ToolId",
                table: "UserToolConfigurations",
                column: "ToolId");

            migrationBuilder.CreateIndex(
                name: "IX_UserToolConfigurations_UpdatedBy",
                table: "UserToolConfigurations",
                column: "UpdatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_UserToolConfigurations_UserId",
                table: "UserToolConfigurations",
                column: "UserId");
        }
    }
}
