namespace Cike.OS.Vector;

/// <summary>
/// 向量存储抽象：建集合 / upsert / 余弦检索 / 删除。相似度固定 COSINE。
/// 原文以元数据 <c>text</c> 随记录存一份作检索副本，命中后直接取，不回关系库；真相在 MySQL，向量库只跟着同步。
/// </summary>
public interface IVectorStore
{
    /// <summary>幂等建集合：已存在则不做任何事。</summary>
    Task EnsureCollectionAsync(string name, int dimension, CancellationToken cancellationToken = default);

    Task UpsertAsync(string name, IReadOnlyList<VectorRecord> records, CancellationToken cancellationToken = default);

    /// <summary>按向量余弦相似检索 topK 条，filter 为空即不过滤。</summary>
    Task<List<VectorSearchHit>> SearchAsync(
        string name,
        ReadOnlyMemory<float> vector,
        int topK,
        VectorFilter? filter = null,
        CancellationToken cancellationToken = default);

    Task DeleteAsync(string name, IReadOnlyCollection<string> ids, CancellationToken cancellationToken = default);

    Task DeleteAsync(string name, VectorFilter filter, CancellationToken cancellationToken = default);

    Task DeleteCollectionAsync(string name, CancellationToken cancellationToken = default);
}
