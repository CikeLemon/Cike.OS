namespace Cike.OS.Domain.Entities;

/// <summary>
/// 会话：一次持续的交谈。第一版只支持单成员，创建时把发起人写成唯一的成员。
/// 摘要覆盖到的位置用一个消息 Id 表示：该消息（含）之前的历史已被摘要取代，之后的消息仍以原文进入上下文。
/// </summary>
public class Conversation : FullAuditedAggregateRoot<long>, IMultiTenant
{
    public long TenantId { get; set; }

    /// <summary>会话属于哪个用户（第一版单成员，即发起人）。</summary>
    public string UserId { get; private set; } = null!;

    public string Title { get; private set; } = null!;

    public string? Summary { get; private set; }

    public long? SummaryUpToMessageId { get; private set; }

    public List<ConversationMember> Members { get; private set; } = [];

    private Conversation()
    {
    }

    public static Conversation Create(string userId, string title)
    {
        var conversation = new Conversation
        {
            UserId = userId,
            Title = title,
        };
        conversation.Members.Add(ConversationMember.Create(userId, ConversationMemberRole.Admin));
        return conversation;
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
