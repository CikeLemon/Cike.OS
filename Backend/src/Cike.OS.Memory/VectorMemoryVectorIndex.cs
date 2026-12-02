using System.Globalization;
using Cike.Core.DependencyInjection;
using Cike.OS.Vector;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;

namespace Cike.OS.Memory;

/// <summary>基于 <see cref="IVectorStore"/> 的语义记忆索引实现；原文随记录存一份，命中后不必再回关系库取。</summary>
public sealed class VectorMemoryVectorIndex(
    IVectorStore vectorStore,
    IEmbeddingGenerator<string, Embedding<float>> embeddingGenerator,
    IOptions<MemoryOptions> options) : IMemoryVectorIndex, ISingletonDependency
{
    public async Task UpsertAsync(long id, string content, MemoryScope scope, CancellationToken cancellationToken = default) =>
        await UpsertManyAsync([(id, content, scope)], cancellationToken);

    public async Task UpsertManyAsync(IReadOnlyList<(long Id, string Content, MemoryScope Scope)> entries, CancellationToken cancellationToken = default)
    {
        if (entries.Count == 0)
        {
            return;
        }

        var vectors = await embeddingGenerator.GenerateAsync(entries.Select(entry => entry.Content), cancellationToken: cancellationToken);
        await EnsureCollectionAsync(vectors[0].Vector.Length, cancellationToken);

        var records = entries.Select((entry, index) =>
        {
            var metadata = entry.Scope.ToMetadata();
            metadata[VectorEpisodicMemoryStore.TextField] = entry.Content;
            return new VectorRecord(entry.Id.ToString(CultureInfo.InvariantCulture), vectors[index].Vector, metadata);
        }).ToList();

        await vectorStore.UpsertAsync(options.Value.SemanticCollectionName, records, cancellationToken);
    }

    public async Task DeleteAsync(long id, CancellationToken cancellationToken = default) =>
        await DeleteManyAsync([id], cancellationToken);

    public async Task DeleteManyAsync(IReadOnlyCollection<long> ids, CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return;
        }

        await vectorStore.DeleteAsync(
            options.Value.SemanticCollectionName,
            VectorFilter.ByIds(ids.Select(id => id.ToString(CultureInfo.InvariantCulture)).ToList()),
            cancellationToken);
    }

    public async Task DeleteByAgentAsync(long tenantId, long agentId, CancellationToken cancellationToken = default)
    {
        var filter = VectorFilter.ByEquality(new Dictionary<string, IReadOnlyCollection<string>>(StringComparer.Ordinal)
        {
            [MemoryScope.TenantField] = [tenantId.ToString(CultureInfo.InvariantCulture)],
            [MemoryScope.AgentField] = [agentId.ToString(CultureInfo.InvariantCulture)],
        });

        await vectorStore.DeleteAsync(options.Value.SemanticCollectionName, filter, cancellationToken);
    }

    public async Task<List<SemanticHit>> SearchAsync(MemoryScope scope, string queryText, int topK, CancellationToken cancellationToken = default)
    {
        var vector = await embeddingGenerator.GenerateVectorAsync(queryText, cancellationToken: cancellationToken);
        await EnsureCollectionAsync(vector.Length, cancellationToken);

        // 有用户时同时召回该用户专属的与全体共享的（user_id = 0）条目
        var userIds = scope.UserId is { } userId
            ? new[] { userId.ToString(CultureInfo.InvariantCulture), "0" }
            : ["0"];
        var filter = VectorFilter.ByEquality(new Dictionary<string, IReadOnlyCollection<string>>(StringComparer.Ordinal)
        {
            [MemoryScope.TenantField] = [scope.TenantId.ToString(CultureInfo.InvariantCulture)],
            [MemoryScope.AgentField] = [scope.AgentId.ToString(CultureInfo.InvariantCulture)],
            [MemoryScope.UserField] = userIds,
        });

        var hits = await vectorStore.SearchAsync(options.Value.SemanticCollectionName, vector, topK, filter, cancellationToken);
        return hits
            .Select(hit => new SemanticHit(
                long.Parse(hit.Id, CultureInfo.InvariantCulture),
                hit.Score,
                hit.Metadata.GetValueOrDefault(VectorEpisodicMemoryStore.TextField) ?? string.Empty))
            .ToList();
    }

    /// <summary>向量维度以生成器实际输出的向量长度为准。</summary>
    private Task EnsureCollectionAsync(int dimension, CancellationToken cancellationToken) =>
        vectorStore.EnsureCollectionAsync(options.Value.SemanticCollectionName, dimension, cancellationToken);
}
