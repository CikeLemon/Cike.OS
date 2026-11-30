namespace Cike.OS.Vector;

/// <summary>
/// 向量库抽象（spec 0014）：只管「存向量、按向量检索、删向量」，相似度固定 COSINE；
/// 具体实现（内存 / Milvus）可替换，向量计算（embedding）不在这一层。
/// </summary>
public interface IVectorStore
{
    /// <summary>确保集合存在；维度以首次写入的向量为准，已存在且维度一致时无操作。</summary>
    Task EnsureCollectionAsync(string name, int dimension, CancellationToken cancellationToken = default);

    Task UpsertAsync(string name, IReadOnlyList<VectorRecord> records, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<VectorSearchHit>> SearchAsync(
        string name,
        ReadOnlyMemory<float> vector,
        int topK,
        VectorFilter? filter = null,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(string name, IReadOnlyList<long> ids, CancellationToken cancellationToken = default);

    /// <summary>按过滤条件删除（删会话时清掉其全部向量）。</summary>
    Task DeleteByFilterAsync(string name, VectorFilter filter, CancellationToken cancellationToken = default);

    Task DeleteCollectionAsync(string name, CancellationToken cancellationToken = default);
}

/// <summary>一条向量记录：Id 为业务实体 Id，Fields 为可过滤 / 可回显的标量字段。</summary>
public sealed record VectorRecord(long Id, ReadOnlyMemory<float> Vector, IReadOnlyDictionary<string, long> Fields);

/// <summary>检索过滤：等值字段 + 可选的「某数值字段 ≤ 上限」。</summary>
public sealed record VectorFilter(IReadOnlyDictionary<string, long> MustEqual, string? MaxField = null, long? MaxValue = null)
{
    public static VectorFilter None { get; } = new(new Dictionary<string, long>());
}

public sealed record VectorSearchHit(long Id, float Score);
