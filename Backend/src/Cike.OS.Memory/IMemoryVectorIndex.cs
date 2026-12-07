namespace Cike.OS.Memory;

/// <summary>记忆条目的向量索引：只用于召回，可以随时按关系库重建。</summary>
public interface IMemoryVectorIndex
{
    Task UpsertAsync(string userId, IReadOnlyList<MemoryEntryView> entries, CancellationToken ct = default);

    Task DeleteAsync(IReadOnlyCollection<long> ids, CancellationToken ct = default);
}