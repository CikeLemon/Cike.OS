namespace Cike.OS.Memory;

/// <summary>语义记忆（记忆条目）的向量索引：按 Id 对齐关系库里的条目，原文以 <c>text</c> 字段随记录存一份。</summary>
public interface IMemoryVectorIndex
{
    Task UpsertAsync(long id, string content, MemoryScope scope, CancellationToken cancellationToken = default);

    /// <summary>批量 upsert（一次 embedding 调用）：提取落库后用。</summary>
    Task UpsertManyAsync(IReadOnlyList<(long Id, string Content, MemoryScope Scope)> entries, CancellationToken cancellationToken = default);

    Task DeleteAsync(long id, CancellationToken cancellationToken = default);

    Task DeleteManyAsync(IReadOnlyCollection<long> ids, CancellationToken cancellationToken = default);

    /// <summary>删掉某个 Agent 下的全部条目索引（删 Agent 时用）。</summary>
    Task DeleteByAgentAsync(long tenantId, long agentId, CancellationToken cancellationToken = default);

    /// <summary>
    /// 在 scope 的租户 / Agent 范围内检索：有用户时命中「该用户的 + 共享的」条目，用户为空时只命中共享的。
    /// </summary>
    Task<List<SemanticHit>> SearchAsync(MemoryScope scope, string queryText, int topK, CancellationToken cancellationToken = default);
}
