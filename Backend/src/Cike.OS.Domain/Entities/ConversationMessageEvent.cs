using Microsoft.Extensions.AI;

namespace Cike.OS.Domain.Entities;

/// <summary>
/// 轮次消息：一个轮次内产生的一条消息（用户输入 / 模型回复 / 工具调用 / 工具结果）。
/// <see cref="Contents"/> 是 Microsoft.Extensions.AI 的多态内容（文本 / 图片引用 / 函数调用 / 函数结果 / 思考），
/// 图片只存 <c>cikefile://{fileId}</c> 引用、不存字节；由 Handler 构造后交给轮次的 <c>AppendEvent</c>。
/// </summary>
public class ConversationMessageEvent : FullAuditedEntity<long>, IMultiTenant
{
    public long TenantId { get; set; }

    public long ConversationMessageId { get; private set; }

    /// <summary>轮次内序号，从 1 起按产生顺序递增。</summary>
    public int Sequence { get; private set; }

    public ChatRole Role { get; private set; }

    public IList<AIContent> Contents { get; private set; } = [];

    /// <summary>模型侧返回的消息 Id；用户消息与没有 Id 的消息为空。</summary>
    public string? MessageId { get; private set; }

    /// <summary>耗时（毫秒）：工具调用 / 工具结果用，其余为空。</summary>
    public int? Duration { get; private set; }

    private ConversationMessageEvent()
    {
    }

    public static ConversationMessageEvent Create(ChatRole role, IList<AIContent> contents, string? messageId = null, int? duration = null)
    {
        return new ConversationMessageEvent
        {
            Role = role,
            Contents = contents,
            MessageId = messageId,
            Duration = duration,
        };
    }

    internal void Attach(long conversationMessageId, int sequence)
    {
        ConversationMessageId = conversationMessageId;
        Sequence = sequence;
    }
}
