using Cike.Core.DependencyInjection;
using Cike.OS.Vector;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace Cike.OS.Memory;

/// <summary>
/// 用向量库做记忆的召回索引：集合 memory_entries，记录 Id = 记忆条目 Id，原文随记录存 text，
/// 元数据 user_id 用于按用户过滤。
/// 向量索引只是用来召回的派生数据，真相在关系库：向量服务不可用时写入照常成功（只记一条警告），召回则什么也找不到。
/// 标记接口自动注册。
/// </summary>
public sealed class MemoryVectorIndex(
    IVectorStore vectorStore,
    IEmbeddingGenerator<string, Embedding<float>> embeddingGenerator,
    ILogger<MemoryVectorIndex> logger) : IMemoryVectorIndex, ISingletonDependency
{
    public const string CollectionName = "memory_entries";

    private const string UserIdField = "user_id";

    public async Task UpsertAsync(string userId, IReadOnlyList<MemoryEntryView> entries, CancellationToken ct = default)
    {
        if (entries.Count == 0)
        {
            return;
        }

        try
        {
            var vectors = await EmbedAsync(entries.Select(x => x.Content), ct);
            await vectorStore.UpsertAsync(CollectionName, entries.Zip(vectors, (entry, vector) => new VectorRecord(
                entry.Id.ToString(),
                vector,
                new Dictionary<string, string> { [UserIdField] = userId, ["text"] = entry.Content })).ToList(), ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "记忆的向量索引没有更新，按内容召回暂时找不到这些记忆。");
        }
    }

    public async Task DeleteAsync(IReadOnlyCollection<long> ids, CancellationToken ct = default)
    {
        try
        {
            await vectorStore.DeleteAsync(CollectionName, ids.Select(x => x.ToString()).ToList(), ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "记忆的向量索引没有删除，按内容召回可能还会找到已删除的记忆。");
        }
    }

    /// <summary>在该用户的记忆里按向量相近程度取前 topK 条。</summary>
    public Task<List<VectorSearchHit>> SearchAsync(string userId, ReadOnlyMemory<float> vector, int topK, CancellationToken ct) =>
        vectorStore.SearchAsync(CollectionName, vector, topK,
            VectorFilter.ByEquality(new Dictionary<string, IReadOnlyCollection<string>> { [UserIdField] = [userId] }), ct);

    /// <summary>把一组文本变成向量，并保证集合已按这个维度建好。</summary>
    public async Task<List<ReadOnlyMemory<float>>> EmbedAsync(IEnumerable<string> texts, CancellationToken ct)
    {
        var embeddings = await embeddingGenerator.GenerateAsync(texts.ToList(), cancellationToken: ct);
        var vectors = embeddings.Select(x => x.Vector).ToList();

        if (vectors.Count > 0)
        {
            await vectorStore.EnsureCollectionAsync(CollectionName, vectors[0].Length, ct);
        }

        return vectors;
    }
}
