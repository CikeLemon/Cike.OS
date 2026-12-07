namespace Cike.OS.Domain.Entities;

/// <summary>
/// 记忆条目：跨会话仍然成立、会影响回答的一条事实，属于租户下的某个用户。
/// 改写时在 <see cref="Revisions"/> 里留下修订前的内容；作废的条目先记一条作废修订，再被删除。
/// </summary>
public class MemoryEntry : FullAuditedAggregateRoot<long>, IMultiTenant
{
    public long TenantId { get; set; }

    public string UserId { get; private set; } = null!;

    public MemoryType Type { get; private set; }

    public string Content { get; private set; } = null!;

    /// <summary>重要性，1 到 10。</summary>
    public int Importance { get; private set; }

    /// <summary>激活度：越高越容易进入模型上下文，随时间衰减、被使用时提升。</summary>
    public double Activation { get; private set; }

    public MemoryEntryStatus Status { get; private set; }

    /// <summary>置顶的条目始终进入模型上下文，不受激活度影响。</summary>
    public bool IsPinned { get; private set; }

    public long SourceConversationId { get; private set; }

    public DateTime? LastUsedAt { get; private set; }

    public List<MemoryEntryRevision> Revisions { get; private set; } = [];

    private MemoryEntry()
    {
    }

    public static MemoryEntry Create(string userId, MemoryType type, string content, int importance, long sourceConversationId)
    {
        var entry = new MemoryEntry
        {
            UserId = userId,
            Type = type,
            Content = content,
            Importance = importance,
            Activation = importance,
            Status = MemoryEntryStatus.Active,
            SourceConversationId = sourceConversationId,
        };
        entry.AddRevision(MemoryRevisionAction.Add, null, content, sourceConversationId);
        return entry;
    }

    /// <summary>被新一轮对话改写：类型或内容发生变化。</summary>
    public void Rewrite(MemoryType type, string content, int importance, long sourceConversationId)
    {
        AddRevision(MemoryRevisionAction.Update, Content, content, sourceConversationId);
        Type = type;
        Content = content;
        Importance = importance;
        Activation = importance;
        Status = MemoryEntryStatus.Active;
    }

    public void SetPinned(bool pinned)
    {
        IsPinned = pinned;
    }

    /// <summary>被使用：提升激活度并记录时间；沉睡的条目因此重新活跃。</summary>
    public void MarkUsed(double activation, DateTime usedAt)
    {
        Activation = activation;
        LastUsedAt = usedAt;
        Status = MemoryEntryStatus.Active;
    }

    public void Sleep()
    {
        Status = MemoryEntryStatus.Sleeping;
    }

    /// <summary>作废：记下一条作废修订（保留作废前的内容），条目随后被删除。</summary>
    public void Retire()
    {
        AddRevision(MemoryRevisionAction.Retire, Content, null, SourceConversationId);
    }

    internal void AddRevision(MemoryRevisionAction action, string? oldContent, string? newContent, long sourceConversationId)
    {
        Revisions.Add(MemoryEntryRevision.Create(action, oldContent, newContent, sourceConversationId));
    }
}
