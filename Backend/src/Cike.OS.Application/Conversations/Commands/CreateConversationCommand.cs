using Cike.Cqrs.Commands;
using Cike.OS.Application.Contracts.Conversations.Dtos;
using Cike.OS.Runtime;

namespace Cike.OS.Application.Conversations.Commands;

/// <summary>创建会话并发出首轮：Handler 建好会话 / 轮次 / 用户消息后把事件流挂回来，由端点枚举并写 SSE。</summary>
public record CreateConversationCommand(CreateConversationDto Dto) : Command
{
    public long ConversationId { get; set; }

    public string? Title { get; set; }

    public long TurnId { get; set; }

    public AgentRun? Run { get; set; }
}