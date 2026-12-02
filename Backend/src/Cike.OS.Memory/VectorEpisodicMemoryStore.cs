using System.Globalization;
using Cike.Core.DependencyInjection;
using Cike.OS.Vector;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;

namespace Cike.OS.Memory;

/// <summary>基于 <see cref="IVectorStore"/> 的情景记忆实现：向量维度取自生成器实际输出的向量长度，集合按需幂等创建。</summary>
public sealed class VectorEpisodicMemoryStore(
    IVectorStore vectorStore,
    IEmbeddingGenerator<string, Embedding<float>> embeddingGenerator,
    IOptions<MemoryOptions> options) : IEpisodicMemoryStore, ISingletonDependency
{
    public const string TextField = "text";

    public async Task AppendAsync(MemoryScope scope, IReadOnlyList<EpisodicMessage> messages, CancellationToken cancellationToken = default)
    {
        if (messages.Count == 0)
        {
            return;
        }

        var vectors = await embeddingGenerator.GenerateAsync(messages.Select(message => message.Text), cancellationToken: cancellationToken);
        await EnsureCollectionAsync(vectors[0].Vector.Length, cancellationToken);

        var records = messages.Select((message, index) =>
        {
            var metadata = scope.ToMetadata();
            metadata[TextField] = message.Text;
            return new VectorRecord(message.Id, vectors[index].Vector, metadata);
        }).ToList();

        await vectorStore.UpsertAsync(options.Value.EpisodicCollectionName, records, cancellationToken);
    }

    public async Task<List<EpisodicHit>> SearchAsync(MemoryScope scope, string queryText, int topK, CancellationToken cancellationToken = default)
    {
        var vector = await embeddingGenerator.GenerateVectorAsync(queryText, cancellationToken: cancellationToken);
        await EnsureCollectionAsync(vector.Length, cancellationToken);
        var hits = await vectorStore.SearchAsync(options.Value.EpisodicCollectionName, vector, topK, scope.ToFilter(), cancellationToken);

        return hits.Select(hit => new EpisodicHit(hit.Id, hit.Score, hit.Metadata.GetValueOrDefault(TextField) ?? string.Empty)).ToList();
    }

    public async Task DeleteByConversationAsync(long tenantId, long conversationId, CancellationToken cancellationToken = default)
    {
        var filter = VectorFilter.ByEquality(new Dictionary<string, IReadOnlyCollection<string>>(StringComparer.Ordinal)
        {
            [MemoryScope.TenantField] = [tenantId.ToString(CultureInfo.InvariantCulture)],
            [MemoryScope.ConversationField] = [conversationId.ToString(CultureInfo.InvariantCulture)],
        });

        await vectorStore.DeleteAsync(options.Value.EpisodicCollectionName, filter, cancellationToken);
    }

    /// <summary>向量维度以生成器实际输出的向量长度为准。</summary>
    private Task EnsureCollectionAsync(int dimension, CancellationToken cancellationToken) =>
        vectorStore.EnsureCollectionAsync(options.Value.EpisodicCollectionName, dimension, cancellationToken);
}
