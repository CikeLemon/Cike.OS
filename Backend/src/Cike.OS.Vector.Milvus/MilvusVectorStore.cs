using Milvus.Client;

namespace Cike.OS.Vector.Milvus;

/// <summary>Milvus 连接选项，绑定配置节 Milvus。</summary>
public sealed class MilvusOptions
{
    public const string SectionName = "Milvus";

    /// <summary>形如 http://localhost:19530；为空表示不启用 Milvus（DI 改用内存实现）。</summary>
    public string Endpoint { get; set; } = string.Empty;

    public string Database { get; set; } = "default";
}

/// <summary>
/// Milvus 实现：一个集合一个 name，固定四列 id / tenant_id / conversation_id / sequence + 向量列 embedding，
/// 主键 id 即业务 Id，相似度 COSINE；过滤条件翻译成 Milvus 的标量表达式。
/// </summary>
public sealed class MilvusVectorStore : IVectorStore
{
    public const string IdField = "id";
    public const string VectorField = "embedding";
    public const string TenantField = "tenant_id";
    public const string ConversationField = "conversation_id";
    public const string SequenceField = "sequence";

    private static readonly string[] ScalarFields = [TenantField, ConversationField, SequenceField];

    private readonly MilvusClient _client;

    public MilvusVectorStore(MilvusClient client)
    {
        _client = client;
    }

    public async Task EnsureCollectionAsync(string name, int dimension, CancellationToken cancellationToken = default)
    {
        if (await _client.HasCollectionAsync(name, cancellationToken: cancellationToken))
        {
            return;
        }

        var schema = new CollectionSchema();
        schema.Fields.AddRange(
        [
            FieldSchema.Create<long>(IdField, isPrimaryKey: true, autoId: false),
            FieldSchema.Create<long>(TenantField),
            FieldSchema.Create<long>(ConversationField),
            FieldSchema.Create<long>(SequenceField),
            FieldSchema.CreateFloatVector(VectorField, dimension),
        ]);
        await _client.CreateCollectionAsync(name, schema, cancellationToken: cancellationToken);
        var collection = _client.GetCollection(name);
        await collection.CreateIndexAsync(VectorField, IndexType.AutoIndex, SimilarityMetricType.Cosine, cancellationToken: cancellationToken);
        await collection.WaitForIndexBuildAsync(VectorField, cancellationToken: cancellationToken);
        await collection.LoadAsync(cancellationToken: cancellationToken);
    }

    public async Task UpsertAsync(string name, IReadOnlyList<VectorRecord> records, CancellationToken cancellationToken = default)
    {
        if (records.Count == 0)
        {
            return;
        }

        var fields = new List<FieldData>
        {
            FieldData.Create(IdField, records.Select(x => x.Id).ToList()),
            FieldData.CreateFloatVector(VectorField, records.Select(x => x.Vector).ToList()),
        };
        foreach (var field in ScalarFields)
        {
            fields.Add(FieldData.Create(field, records.Select(x => x.Fields.GetValueOrDefault(field)).ToList()));
        }

        await _client.GetCollection(name).UpsertAsync(fields, cancellationToken: cancellationToken);
    }

    public async Task<IReadOnlyList<VectorSearchHit>> SearchAsync(
        string name,
        ReadOnlyMemory<float> vector,
        int topK,
        VectorFilter? filter = null,
        CancellationToken cancellationToken = default)
    {
        if (!await _client.HasCollectionAsync(name, cancellationToken: cancellationToken))
        {
            return [];
        }

        var parameters = new SearchParameters { Expression = BuildFilter(filter) };
        parameters.OutputFields.Add(IdField);
        var results = await _client.GetCollection(name).SearchAsync(
            VectorField,
            [vector],
            SimilarityMetricType.Cosine,
            topK,
            parameters,
            cancellationToken);

        var hits = results.GetHits(0);
        return hits.Select(hit => new VectorSearchHit(Convert.ToInt64(hit.Id), hit.Score)).ToList();
    }

    public Task DeleteAsync(string name, IReadOnlyList<long> ids, CancellationToken cancellationToken = default) =>
        _client.GetCollection(name).DeleteAsync(
            string.Join(" || ", ids.Select(x => $"{IdField} == {x}")),
            null,
            cancellationToken);

    public Task DeleteByFilterAsync(string name, VectorFilter filter, CancellationToken cancellationToken = default) =>
        _client.GetCollection(name).DeleteAsync(BuildFilter(filter) ?? "true", null, cancellationToken);

    public Task DeleteCollectionAsync(string name, CancellationToken cancellationToken = default) =>
        _client.GetCollection(name).DropAsync(cancellationToken);

    private static string? BuildFilter(VectorFilter? filter)
    {
        if (filter == null)
        {
            return null;
        }

        var parts = filter.MustEqual.Select(x => $"{x.Key} == {x.Value}").ToList();
        if (filter.MaxField != null && filter.MaxValue != null)
        {
            parts.Add($"{filter.MaxField} <= {filter.MaxValue}");
        }

        return parts.Count == 0 ? null : string.Join(" and ", parts);
    }
}
