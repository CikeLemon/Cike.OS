using Cike.Cqrs.Commands;
using Cike.OS.Application.Contracts.Conversations.Dtos;
using Cike.OS.Runtime;

namespace Cike.OS.Application.Conversations.Commands;

/// <summary>向已有会话发送一条消息。</summary>
public record SendMessageCommand(long ConversationId, SendConversationMessageDto Dto) : Command
{
    public long TurnId { get; set; }

    public AgentRun? Run { get; set; }
}