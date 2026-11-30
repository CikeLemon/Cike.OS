namespace Cike.OS.Domain.Entities;

/// <summary>
/// 会话（租户级聚合根）：围绕唯一一个 Agent 的对话单元，创建时定 Agent、之后不可换；
/// 标题在首条消息发出时生成、可重命名；会话摘要随对话增长只向前推进（ADR 0009）。
/// 创建走 <see cref="Create"/>；非空 / 长度等单字段规则、Agent 是否存在一律在 FluentValidation 与 Handler。
/// </summary>
public class Conversation : FullAuditedAggregateRoot<long>, IMultiTenant
{
    public long TenantId { get; set; }

    public string Title { get; private set; } = null!;

    /// <summary>会话类型；本期恒为 Agent，工作流类型不在范围内。</summary>
    public ConversationType Type { get; private set; } = ConversationType.Agent;

    public long AgentId { get; private set; }

    /// <summary>会话摘要（被挤出窗口的早期轮次的概括），没有摘要时为空。</summary>
    public string? Summary { get; private set; }

    /// <summary>摘要覆盖到的轮次序号（含）；窗口取序号大于它的轮次。</summary>
    public long? SummaryUpToSequence { get; private set; }

    private Conversation()
    {
    }

    public static Conversation Create(long agentId, string title)
    {
        return new Conversation
        {
            AgentId = agentId,
            Title = title,
        };
    }

    public void Rename(string title)
    {
        Title = title;
    }

    /// <summary>推进摘要：只允许向前（新覆盖点必须大于旧覆盖点），这是聚合内不变量。</summary>
    public void AdvanceSummary(string summary, long upToSequence)
    {
        if (SummaryUpToSequence != null && upToSequence <= SummaryUpToSequence)
        {
            throw new UserFriendlyException("会话摘要只能向前推进。");
        }

        Summary = summary;
        SummaryUpToSequence = upToSequence;
    }
}
