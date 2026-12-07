namespace Cike.OS.Memory;

/// <summary>记忆条目的读写入口：真相在关系库，由 Application 层实现；运行时与召回只通过它取用。</summary>
public interface IMemoryEntryStore
{
    /// <summary>取某用户全部活跃的条目（含置顶），由调用方按衰减后的激活度挑选。</summary>
    Task<List<MemoryEntryView>> GetActiveAsync(string userId, CancellationToken ct = default);

    Task<List<MemoryEntryView>> GetByIdsAsync(IReadOnlyCollection<long> ids, CancellationToken ct = default);

    /// <summary>落库一轮抽取的结果，并同步向量索引。</summary>
    Task ApplyAsync(string userId, long sourceConversationId, IReadOnlyList<MemoryChange> changes, CancellationToken ct = default);

    /// <summary>记录哪些条目在这一轮被用到（提升激活度、沉睡的重新活跃），哪些已经衰减到沉睡线以下。</summary>
    Task MarkUsedAsync(IReadOnlyCollection<long> usedIds, DateTime usedAt, IReadOnlyCollection<long> toSleep, CancellationToken ct = default);
}
