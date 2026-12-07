using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Cike.OS.EntityFrameworkCore.Migrations
{
    /// <inheritdoc />
    public partial class ConversationMessageSequence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Conversations_TenantId_UserId",
                table: "Conversations");

            migrationBuilder.DropIndex(
                name: "IX_ConversationMessages_ConversationId_Sequence",
                table: "ConversationMessages");

            migrationBuilder.DropColumn(
                name: "UserId",
                table: "Conversations");

            migrationBuilder.AddColumn<long>(
                name: "LastMessageSequence",
                table: "Conversations",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AlterColumn<long>(
                name: "Sequence",
                table: "ConversationMessages",
                type: "bigint",
                nullable: false,
                defaultValueSql: "0",
                oldClrType: typeof(long),
                oldType: "bigint");

            migrationBuilder.AddColumn<DateTime>(
                name: "CompletedAt",
                table: "ConversationMessages",
                type: "datetime(6)",
                nullable: false,
                defaultValueSql: "'1970-01-01 00:00:00'");

            // 旧逻辑「查最大值再加一」在并发发送时可能给同一会话写入重复序号：建唯一索引前先按会话内创建顺序重新编号（见 docs/adr/0004）
            migrationBuilder.Sql(
                """
                UPDATE ConversationMessages m
                JOIN (
                    SELECT Id, ROW_NUMBER() OVER (PARTITION BY ConversationId ORDER BY Id) AS NewSequence
                    FROM ConversationMessages
                ) r ON r.Id = m.Id
                SET m.Sequence = r.NewSequence
                WHERE m.Sequence <> r.NewSequence
                """);

            // 现有会话：计数从已有消息的最大序号接着排
            migrationBuilder.Sql(
                "UPDATE Conversations c SET LastMessageSequence = (SELECT COALESCE(MAX(m.Sequence), 0) FROM ConversationMessages m WHERE m.ConversationId = c.Id)");

            migrationBuilder.CreateIndex(
                name: "IX_ConversationMessages_ConversationId_Sequence",
                table: "ConversationMessages",
                columns: new[] { "ConversationId", "Sequence" },
                unique: true);

            // 消息序号由数据库分配：插入消息时给这个会话的计数加一并写入消息，行锁让同一会话的并发插入串行（见 docs/adr/0004）
            migrationBuilder.Sql(
                """
                CREATE TRIGGER trg_ConversationMessages_Sequence
                BEFORE INSERT ON ConversationMessages
                FOR EACH ROW
                BEGIN
                    UPDATE Conversations SET LastMessageSequence = LastMessageSequence + 1 WHERE Id = NEW.ConversationId;
                    SET NEW.Sequence = (SELECT LastMessageSequence FROM Conversations WHERE Id = NEW.ConversationId);
                END
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TRIGGER IF EXISTS trg_ConversationMessages_Sequence");

            migrationBuilder.DropIndex(
                name: "IX_ConversationMessages_ConversationId_Sequence",
                table: "ConversationMessages");

            migrationBuilder.DropColumn(
                name: "LastMessageSequence",
                table: "Conversations");

            migrationBuilder.DropColumn(
                name: "CompletedAt",
                table: "ConversationMessages");

            migrationBuilder.AddColumn<string>(
                name: "UserId",
                table: "Conversations",
                type: "varchar(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "")
                .Annotation("MySql:CharSet", "utf8mb4");

            // 旧代码按 UserId 判断会话归属：回滚后从审计字段恢复，否则所有会话都对用户不可见
            migrationBuilder.Sql("UPDATE Conversations SET UserId = CAST(CreatedBy AS CHAR)");

            migrationBuilder.AlterColumn<long>(
                name: "Sequence",
                table: "ConversationMessages",
                type: "bigint",
                nullable: false,
                oldClrType: typeof(long),
                oldType: "bigint",
                oldDefaultValueSql: "0");

            migrationBuilder.CreateIndex(
                name: "IX_Conversations_TenantId_UserId",
                table: "Conversations",
                columns: new[] { "TenantId", "UserId" });

            migrationBuilder.CreateIndex(
                name: "IX_ConversationMessages_ConversationId_Sequence",
                table: "ConversationMessages",
                columns: new[] { "ConversationId", "Sequence" });
        }
    }
}
