using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Cike.OS.EntityFrameworkCore.Migrations
{
    /// <inheritdoc />
    public partial class MemoryEntry : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "MemoryEntries",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false),
                    TenantId = table.Column<long>(type: "bigint", nullable: false),
                    UserId = table.Column<long>(type: "bigint", nullable: true),
                    AgentId = table.Column<long>(type: "bigint", nullable: false),
                    Type = table.Column<int>(type: "int", nullable: false),
                    Content = table.Column<string>(type: "varchar(2000)", maxLength: 2000, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    SourceConversationId = table.Column<long>(type: "bigint", nullable: true),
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
                    table.PrimaryKey("PK_MemoryEntries", x => x.Id);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_MemoryEntries_AgentId",
                table: "MemoryEntries",
                column: "AgentId");

            migrationBuilder.CreateIndex(
                name: "IX_MemoryEntries_AgentId_UserId",
                table: "MemoryEntries",
                columns: new[] { "AgentId", "UserId" });

            migrationBuilder.CreateIndex(
                name: "IX_MemoryEntries_CreatedBy",
                table: "MemoryEntries",
                column: "CreatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_MemoryEntries_IsDeleted",
                table: "MemoryEntries",
                column: "IsDeleted");

            migrationBuilder.CreateIndex(
                name: "IX_MemoryEntries_TenantId",
                table: "MemoryEntries",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_MemoryEntries_Type",
                table: "MemoryEntries",
                column: "Type");

            migrationBuilder.CreateIndex(
                name: "IX_MemoryEntries_UpdatedBy",
                table: "MemoryEntries",
                column: "UpdatedBy");

            migrationBuilder.CreateIndex(
                name: "IX_MemoryEntries_UserId",
                table: "MemoryEntries",
                column: "UserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MemoryEntries");
        }
    }
}
