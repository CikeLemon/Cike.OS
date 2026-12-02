namespace Cike.OS.Domain.Entities;

/// <summary>
/// 记忆条目（租户级聚合根）：关于某个用户 × 某个 Agent 的一条长期记忆——事实 / 纠正 / 偏好 / 进行中的事项。
/// <see cref="UserId"/> 为空表示该 Agent 下全体用户共享（管理端手动添加的条目）。
/// 创建走 <see cref="Create"/>；非空 / 长度 / 枚举合法性一律在 FluentValidation，Agent 是否存在在 Handler，这里不做校验。
/// </summary>
public class MemoryEntry : FullAuditedAggregateRoot<long>, IMultiTenant
{
    public long TenantId { get; set; }

    /// <summary>所属用户；空 = 该 Agent 下全体用户共享。创建后不可变。</summary>
    public long? UserId { get; private set; }

    /// <summary>所属 Agent。创建后不可变。</summary>
    public long AgentId { get; private set; }

    public MemoryType Type { get; private set; }

    public string Content { get; private set; } = null!;

    /// <summary>提取产生这条记忆的来源会话；手动添加为空。</summary>
    public long? SourceConversationId { get; private set; }

    private MemoryEntry()
    {
    }

    public static MemoryEntry Create(long? userId, long agentId, MemoryType type, string content, long? sourceConversationId)
    {
        return new MemoryEntry
        {
            UserId = userId,
            AgentId = agentId,
            Type = type,
            Content = content,
            SourceConversationId = sourceConversationId,
        };
    }

    /// <summary>改写内容与类型；所属 Agent 与用户不可变。</summary>
    public void Rewrite(MemoryType type, string content)
    {
        Type = type;
        Content = content;
    }
}
