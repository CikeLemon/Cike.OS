using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Cike.OS.EntityFrameworkCore.Migrations
{
    /// <inheritdoc />
    public partial class RemoveConversationMessageEventSequenceAndDuration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ConversationMessageEvents_ConversationMessageId_Sequence",
                table: "ConversationMessageEvents");

            migrationBuilder.DropColumn(
                name: "Duration",
                table: "ConversationMessageEvents");

            migrationBuilder.DropColumn(
                name: "Sequence",
                table: "ConversationMessageEvents");

            migrationBuilder.CreateIndex(
                name: "IX_ConversationMessageEvents_ConversationMessageId_CreatedAt",
                table: "ConversationMessageEvents",
                columns: new[] { "ConversationMessageId", "CreatedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ConversationMessageEvents_ConversationMessageId_CreatedAt",
                table: "ConversationMessageEvents");

            migrationBuilder.AddColumn<int>(
                name: "Duration",
                table: "ConversationMessageEvents",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Sequence",
                table: "ConversationMessageEvents",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateIndex(
                name: "IX_ConversationMessageEvents_ConversationMessageId_Sequence",
                table: "ConversationMessageEvents",
                columns: new[] { "ConversationMessageId", "Sequence" });
        }
    }
}
