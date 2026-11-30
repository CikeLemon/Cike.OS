using Cike.Cqrs.Commands;
using Cike.OS.Runtime;

namespace Cike.OS.Application.Conversations.Commands;

/// <summary>对最后一个轮次重新生成：清掉用户消息之后的事件，以轮次自己的模型快照再跑一遍。</summary>
public record RegenerateConversationMessageCommand(long ConversationId, long MessageId) : Command
{
    public long TurnId { get; set; }

    public AgentRun? Run { get; set; }
}