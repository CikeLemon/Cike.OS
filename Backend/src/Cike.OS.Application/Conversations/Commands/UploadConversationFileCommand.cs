using Microsoft.AspNetCore.Http;

namespace Cike.OS.Application.Conversations.Commands;

public record UploadConversationFileCommand(IFormFileCollection Files, long? ConversationId) : Command
{
    public List<ConversationFileDto> Result { get; set; } = [];
}
