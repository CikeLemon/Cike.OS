namespace Cike.OS.Memory;

/// <summary>按用户这句话检索相关的记忆，含沉睡的条目。</summary>
public interface IMemoryRecall
{
    Task<List<MemoryEntryView>> RecallAsync(string userId, string query, int topK, CancellationToken ct = default);
}