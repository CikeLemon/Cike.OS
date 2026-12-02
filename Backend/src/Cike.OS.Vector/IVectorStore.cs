namespace Cike.OS.Vector;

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
