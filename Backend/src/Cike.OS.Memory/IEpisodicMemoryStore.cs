namespace Cike.OS.Memory;

/// <summary>情景记忆：每轮消息原文向量化后存起来，下一轮按当前输入做语义检索。检索按用户 × Agent 跨会话召回。</summary>
public interface IEpisodicMemoryStore
{
    Task AppendAsync(MemoryScope scope, IReadOnlyList<EpisodicMessage> messages, CancellationToken cancellationToken = default);

    /// <summary>在 scope 的租户 / 用户 / Agent 范围内跨会话检索（忽略 ConversationId）。</summary>
    Task<List<EpisodicHit>> SearchAsync(MemoryScope scope, string queryText, int topK, CancellationToken cancellationToken = default);

    Task DeleteByConversationAsync(long tenantId, long conversationId, CancellationToken cancellationToken = default);
}
