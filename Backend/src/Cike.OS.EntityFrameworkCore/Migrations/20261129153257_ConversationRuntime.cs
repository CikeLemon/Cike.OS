using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Cike.OS.EntityFrameworkCore.Migrations
{
    /// <inheritdoc />
    public partial class ConversationRuntime : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ConversationMessages_ConversationId",
                table: "ConversationMessages");

            migrationBuilder.DropIndex(
                name: "IX_ConversationMessages_SenderId",
                table: "ConversationMessages");

            migrationBuilder.DropIndex(
                name: "IX_ConversationMessageEvents_ConversationId",
                table: "ConversationMessageEvents");

            migrationBuilder.DropIndex(
                name: "IX_ConversationFiles_Sender",
                table: "ConversationFiles");

            migrationBuilder.DropColumn(
                name: "SenderRole",
                table: "ConversationMessages");

            migrationBuilder.DropColumn(
                name: "ActionId",
                table: "ConversationMessageEvents");

            migrationBuilder.DropColumn(
                name: "ActionName",
                table: "ConversationMessageEvents");

            migrationBuilder.DropColumn(
                name: "ConcurrencyStamp",
                table: "ConversationMessageEvents");

            migrationBuilder.DropColumn(
                name: "Content",
                table: "ConversationMessageEvents");

            migrationBuilder.DropColumn(
                name: "ConversationId",
                table: "ConversationMessageEvents");

            migrationBuilder.DropColumn(
                name: "Sender",
                table: "ConversationFiles");

            migrationBuilder.RenameColumn(
                name: "SenderId",
                table: "ConversationMessages",
                newName: "Sequence");

            migrationBuilder.RenameColumn(
                name: "Type",
                table: "ConversationMessageEvents",
                newName: "Role");

            migrationBuilder.AddColumn<string>(
                name: "Summary",
                table: "Conversations",
                type: "longtext",
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<long>(
                name: "SummaryUpToSequence",
                table: "Conversations",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ErrorMessage",
                table: "ConversationMessages",
                type: "varchar(512)",
                maxLength: 512,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "ModelName",
                table: "ConversationMessages",
                type: "varchar(128)",
                maxLength: 128,
                nullable: false,
                defaultValue: "")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<long>(
                name: "ModelProviderId",
                table: "ConversationMessages",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<int>(
                name: "ReasoningEffort",
                table: "ConversationMessages",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Status",
                table: "ConversationMessages",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AlterColumn<int>(
                name: "Duration",
                table: "ConversationMessageEvents",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AddColumn<string>(
                name: "Contents",
                table: "ConversationMessageEvents",
                type: "json",
                nullable: false)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "MessageId",
                table: "ConversationMessageEvents",
                type: "varchar(128)",
                maxLength: 128,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<int>(
                name: "Sequence",
                table: "ConversationMessageEvents",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AlterColumn<long>(
                name: "ConversationId",
                table: "ConversationFiles",
                type: "bigint",
                nullable: true,
                oldClrType: typeof(long),
                oldType: "bigint");

            migrationBuilder.AddColumn<string>(
                name: "ConcurrencyStamp",
                table: "ConversationFiles",
                type: "varchar(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "UploaderId",
                table: "ConversationFiles",
                type: "varchar(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_ConversationMessages_Status",
                table: "ConversationMessages",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_ConversationMessages_TenantId_ConversationId_Sequence",
                table: "ConversationMessages",
                columns: new[] { "TenantId", "ConversationId", "Sequence" });

            migrationBuilder.CreateIndex(
                name: "IX_ConversationFiles_UploaderId",
                table: "ConversationFiles",
                column: "UploaderId");

            migrationBuilder.AddForeignKey(
                name: "FK_ConversationMessageEvents_ConversationMessages_ConversationM~",
                table: "ConversationMessageEvents",
                column: "ConversationMessageId",
                principalTable: "ConversationMessages",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ConversationMessageEvents_ConversationMessages_ConversationM~",
                table: "ConversationMessageEvents");

            migrationBuilder.DropIndex(
                name: "IX_ConversationMessages_Status",
                table: "ConversationMessages");

            migrationBuilder.DropIndex(
                name: "IX_ConversationMessages_TenantId_ConversationId_Sequence",
                table: "ConversationMessages");

            migrationBuilder.DropIndex(
                name: "IX_ConversationFiles_UploaderId",
                table: "ConversationFiles");

            migrationBuilder.DropColumn(
                name: "Summary",
                table: "Conversations");

            migrationBuilder.DropColumn(
                name: "SummaryUpToSequence",
                table: "Conversations");

            migrationBuilder.DropColumn(
                name: "ErrorMessage",
                table: "ConversationMessages");

            migrationBuilder.DropColumn(
                name: "ModelName",
                table: "ConversationMessages");

            migrationBuilder.DropColumn(
                name: "ModelProviderId",
                table: "ConversationMessages");

            migrationBuilder.DropColumn(
                name: "ReasoningEffort",
                table: "ConversationMessages");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "ConversationMessages");

            migrationBuilder.DropColumn(
                name: "Contents",
                table: "ConversationMessageEvents");

            migrationBuilder.DropColumn(
                name: "MessageId",
                table: "ConversationMessageEvents");

            migrationBuilder.DropColumn(
                name: "Sequence",
                table: "ConversationMessageEvents");

            migrationBuilder.DropColumn(
                name: "ConcurrencyStamp",
                table: "ConversationFiles");

            migrationBuilder.DropColumn(
                name: "UploaderId",
                table: "ConversationFiles");

            migrationBuilder.RenameColumn(
                name: "Sequence",
                table: "ConversationMessages",
                newName: "SenderId");

            migrationBuilder.RenameColumn(
                name: "Role",
                table: "ConversationMessageEvents",
                newName: "Type");

            migrationBuilder.AddColumn<string>(
                name: "SenderRole",
                table: "ConversationMessages",
                type: "varchar(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AlterColumn<int>(
                name: "Duration",
                table: "ConversationMessageEvents",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ActionId",
                table: "ConversationMessageEvents",
                type: "varchar(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "ActionName",
                table: "ConversationMessageEvents",
                type: "varchar(128)",
                maxLength: 128,
                nullable: false,
                defaultValue: "")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "ConcurrencyStamp",
                table: "ConversationMessageEvents",
                type: "varchar(40)",
                maxLength: 40,
                nullable: false,
                defaultValue: "")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "Content",
                table: "ConversationMessageEvents",
                type: "longtext",
                nullable: false)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<long>(
                name: "ConversationId",
                table: "ConversationMessageEvents",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AlterColumn<long>(
                name: "ConversationId",
                table: "ConversationFiles",
                type: "bigint",
                nullable: false,
                defaultValue: 0L,
                oldClrType: typeof(long),
                oldType: "bigint",
                oldNullable: true);

            migrationBuilder.AddColumn<long>(
                name: "Sender",
                table: "ConversationFiles",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.CreateIndex(
                name: "IX_ConversationMessages_ConversationId",
                table: "ConversationMessages",
                column: "ConversationId");

            migrationBuilder.CreateIndex(
                name: "IX_ConversationMessages_SenderId",
                table: "ConversationMessages",
                column: "SenderId");

            migrationBuilder.CreateIndex(
                name: "IX_ConversationMessageEvents_ConversationId",
                table: "ConversationMessageEvents",
                column: "ConversationId");

            migrationBuilder.CreateIndex(
                name: "IX_ConversationFiles_Sender",
                table: "ConversationFiles",
                column: "Sender");
        }
    }
}
