using Cike.OS.Application.Contracts.Conversations.Dtos;

namespace Cike.OS.Application.Conversations.Commands;

/// <summary>创建会话并发送第一条消息。没有「只创建空会话」的用例。</summary>
public record CreateConversationCommand(SendMessageDto Dto) : Command
{
    public SendMessageResultDto? Result { get; set; }
}