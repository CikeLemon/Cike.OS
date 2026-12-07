namespace Cike.OS.Domain.Entities;

/// <summary>
/// 会话：一次持续的交谈，属于创建它的用户（审计字段 CreatedBy）。
/// 摘要覆盖到的位置用一个消息 Id 表示：该消息（含）之前的历史已被摘要取代，之后的消息仍以原文进入上下文。
/// </summary>
public class Conversation : FullAuditedAggregateRoot<long>, IMultiTenant
{
    public long TenantId { get; set; }

    public string Title { get; private set; } = null!;

    public string? Summary { get; private set; }

    public long? SummaryUpToMessageId { get; private set; }

    /// <summary>已经分配给这个会话的最后一条消息的序号。由数据库触发器在插入消息时递增（见 docs/adr/0004），程序只读、不赋值。</summary>
    public long LastMessageSequence { get; private set; }

    public List<ConversationMember> Members { get; private set; } = [];

    private Conversation()
    {
    }

    public static Conversation Create(string title)
    {
        return new Conversation
        {
            Title = title,
        };
    }

    public void Rename(string title)
    {
        Title = title;
    }

    public void UpdateSummary(string summary, long upToMessageId)
    {
        Summary = summary;
        SummaryUpToMessageId = upToMessageId;
    }
}
