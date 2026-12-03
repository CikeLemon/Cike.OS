using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using Cike.Core.DependencyInjection;
using Cike.OS.Vector;
using Microsoft.Extensions.Options;
using Milvus.Client;

namespace Cike.OS.Vector.Milvus;

/// <summary>
/// Milvus 实现（Milvus.Client V1 API）。集合是固定形状：主键 id（VarChar）+ vector（FloatVector）+ text（VarChar，原文）
/// + 六个 Int64 标量列（tenant_id / user_id / agent_id / conversation_id / message_id / sequence），元数据里没有的键写 0。
/// 只有 id 与六个标量键能参与过滤，其余元数据键不入库。
/// <see cref="DependencyAttribute.ReplaceServices"/>：加载了 Milvus 模块就盖掉默认的进程内 <see cref="InMemoryVectorStore"/>，成为 <see cref="IVectorStore"/>。
/// </summary>
[Dependency(ReplaceServices = true)]
public sealed class MilvusVectorStore(IOptions<MilvusVectorOptions> options) : IVectorStore, ISingletonDependency
{
    private const string IdField = "id";
    private const string VectorField = "vector";
    private const string TextField = "text";
    private const int MaxIdLength = 64;
    private const int MaxTextLength = 60000;

    /// <summary>固定标量列；顺序即插入列的顺序。</summary>
    private static readonly string[] ScalarFields = ["tenant_id", "user_id", "agent_id", "conversation_id", "message_id", "sequence"];

    private readonly Lazy<MilvusClient> _client = new(() => new MilvusClient(new Uri(options.Value.Endpoint), database: options.Value.Database));

    private readonly ConcurrentDictionary<string, Task> _collectionReady = new(StringComparer.Ordinal);

    public Task EnsureCollectionAsync(string name, int dimension, CancellationToken cancellationToken = default)
    {
        // 建集合 + 建索引 + 加载只做一次；并发调用共享同一个任务。失败的任务要移除，否则 Milvus 恢复后也永远拿到那个失败
        var task = _collectionReady.GetOrAdd(name, _ => CreateCollectionAsync(name, dimension, cancellationToken));
        if (task.IsFaulted)
        {
            _collectionReady.TryRemove(name, out _);
        }

        return task;
    }

    public async Task UpsertAsync(string name, IReadOnlyList<VectorRecord> records, CancellationToken cancellationToken = default)
    {
        if (records.Count == 0)
        {
            return;
        }

        var fields = new List<FieldData>
        {
            new FieldData<string>(IdField, records.Select(record => record.Id).ToList()),
            FieldData.CreateFloatVector(VectorField, records.Select(record => record.Vector).ToList()),
            new FieldData<string>(TextField, records.Select(record => record.Metadata.GetValueOrDefault(TextField) ?? string.Empty).ToList()),
        };

        foreach (var field in ScalarFields)
        {
            fields.Add(new FieldData<long>(field, records.Select(record => ToInt64(record.Metadata, field)).ToList()));
        }

        await _client.Value.GetCollection(name).UpsertAsync(fields, null, cancellationToken);
    }

    public async Task<List<VectorSearchHit>> SearchAsync(
        string name,
        ReadOnlyMemory<float> vector,
        int topK,
        VectorFilter? filter = null,
        CancellationToken cancellationToken = default)
    {
        var parameters = new SearchParameters();
        parameters.OutputFields.Add(TextField);
        foreach (var field in ScalarFields)
        {
            parameters.OutputFields.Add(field);
        }

        if (filter != null && !filter.IsEmpty)
        {
            parameters.Expression = ToExpression(filter);
        }

        var results = await _client.Value.GetCollection(name).SearchAsync(
            VectorField,
            new[] { vector },
            SimilarityMetricType.Cosine,
            topK,
            parameters,
            cancellationToken);

        return results.GetHits()
            .Select(hit => new VectorSearchHit(hit.Id.ToString()!, hit.Score, ToMetadata(hit.Fields)))
            .ToList();
    }

    public Task DeleteAsync(string name, IReadOnlyCollection<string> ids, CancellationToken cancellationToken = default) =>
        DeleteAsync(name, VectorFilter.ByIds(ids), cancellationToken);

    public async Task DeleteAsync(string name, VectorFilter filter, CancellationToken cancellationToken = default)
    {
        var expression = ToExpression(filter);
        if (expression.Length > 0)
        {
            await _client.Value.GetCollection(name).DeleteAsync(expression, null, cancellationToken);
        }
    }

    public async Task DeleteCollectionAsync(string name, CancellationToken cancellationToken = default)
    {
        _collectionReady.TryRemove(name, out _);

        if (await _client.Value.HasCollectionAsync(name, cancellationToken: cancellationToken))
        {
            await _client.Value.GetCollection(name).DropAsync(cancellationToken);
        }
    }

    private async Task CreateCollectionAsync(string name, int dimension, CancellationToken cancellationToken)
    {
        if (await _client.Value.HasCollectionAsync(name, cancellationToken: cancellationToken))
        {
            return;
        }

        var fields = new List<FieldSchema>
        {
            FieldSchema.CreateVarchar(IdField, MaxIdLength, isPrimaryKey: true),
            FieldSchema.CreateFloatVector(VectorField, dimension),
            FieldSchema.CreateVarchar(TextField, MaxTextLength),
        };

        foreach (var field in ScalarFields)
        {
            fields.Add(FieldSchema.Create<long>(field));
        }

        var collection = await _client.Value.CreateCollectionAsync(name, fields, cancellationToken: cancellationToken);
        await collection.CreateIndexAsync(VectorField, IndexType.AutoIndex, SimilarityMetricType.Cosine, cancellationToken: cancellationToken);
        await collection.LoadAsync(cancellationToken: cancellationToken);
    }

    private static long ToInt64(Dictionary<string, string> metadata, string field) =>
        long.TryParse(metadata.GetValueOrDefault(field), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : 0;

    private static Dictionary<string, string> ToMetadata(IReadOnlyDictionary<string, object?> fields) =>
        fields.ToDictionary(pair => pair.Key, pair => Convert.ToString(pair.Value, CultureInfo.InvariantCulture) ?? string.Empty);

    private static string Quote(string value) => new StringBuilder(value.Length + 2).Append('"').Append(value.Replace("\"", "\\\"")).Append('"').ToString();

    /// <summary>把过滤翻成 Milvus 表达式：主键与标量列都是等值 in，数值条件是 ≤。只支持固定标量列上的条件。</summary>
    private static string ToExpression(VectorFilter filter)
    {
        var clauses = new List<string>();

        foreach (var (field, values) in filter.EqualFields)
        {
            if (values.Count == 0)
            {
                continue;
            }

            var literals = field == VectorFilter.PrimaryKeyField
                ? values.Select(Quote)
                : values.Select(value => long.Parse(value, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture));
            clauses.Add($"{field} in [{string.Join(", ", literals)}]");
        }

        if (filter.LessThanOrEqual is { } range)
        {
            clauses.Add($"{range.Field} <= {range.Value.ToString(CultureInfo.InvariantCulture)}");
        }

        return string.Join(" and ", clauses);
    }
}
