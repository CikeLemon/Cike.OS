using Cike.OS.Application.Contracts.Conversations.Dtos;

namespace Cike.OS.Application.Conversations.Commands;

/// <summary>在已有会话里发送消息。</summary>
public record SendMessageCommand(long ConversationId, SendMessageDto Dto) : Command
{
    public SendMessageResultDto? Result { get; set; }
}