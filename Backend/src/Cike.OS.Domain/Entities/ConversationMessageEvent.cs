using Microsoft.Extensions.AI;

namespace Cike.OS.Domain.Entities;

/// <summary>消息事件：处理过程中产生的一条完整消息（用户输入、模型回复、工具调用或工具结果）。</summary>
public class ConversationMessageEvent : FullAuditedEntity<long>, IMultiTenant
{
    public long TenantId { get; set; }

    public long ConversationMessageId { get; private set; }

    /// <summary>在所属消息内的序号，从 1 起递增。</summary>
    public int Sequence { get; private set; }

    public ChatRole Role { get; private set; }

    public IList<AIContent> Contents { get; private set; } = [];

    public int? Duration { get; private set; }

    private ConversationMessageEvent()
    {
    }

    public static ConversationMessageEvent Create(long messageId, int sequence, ChatRole role, IEnumerable<AIContent> contents)
    {
        return new ConversationMessageEvent
        {
            ConversationMessageId = messageId,
            Sequence = sequence,
            Role = role,
            Contents = contents.ToList(),
        };
    }
}
