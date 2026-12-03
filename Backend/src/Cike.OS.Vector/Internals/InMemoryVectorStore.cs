using System.Collections.Concurrent;
using Cike.Core.DependencyInjection;

namespace Cike.OS.Vector;

/// <summary>
/// 进程内向量存储：逐条余弦相似。标记接口自动注册为默认 <see cref="IVectorStore"/>，给测试与没加载 Milvus 模块的环境用；
/// Milvus 类库的实现用 <see cref="DependencyAttribute.ReplaceServices"/> 盖掉它。
/// </summary>
public sealed class InMemoryVectorStore : IVectorStore, ISingletonDependency
{
    private readonly ConcurrentDictionary<string, Collection> _collections = new(StringComparer.Ordinal);

    public Task EnsureCollectionAsync(string name, int dimension, CancellationToken cancellationToken = default)
    {
        var collection = _collections.GetOrAdd(name, _ => new Collection(dimension));

        if (collection.Dimension != dimension)
        {
            throw new InvalidOperationException($"向量集合「{name}」已按 {collection.Dimension} 维创建，不能再按 {dimension} 维使用。");
        }

        return Task.CompletedTask;
    }

    public Task UpsertAsync(string name, IReadOnlyList<VectorRecord> records, CancellationToken cancellationToken = default)
    {
        var collection = _collections.GetOrAdd(name, _ => new Collection(records.Count > 0 ? records[0].Vector.Length : 0));
        collection.Upsert(records);
        return Task.CompletedTask;
    }

    public Task<List<VectorSearchHit>> SearchAsync(
        string name,
        ReadOnlyMemory<float> vector,
        int topK,
        VectorFilter? filter = null,
        CancellationToken cancellationToken = default)
    {
        if (!_collections.TryGetValue(name, out var collection))
        {
            return Task.FromResult<List<VectorSearchHit>>([]);
        }

        return Task.FromResult(collection.Search(vector, topK, filter));
    }

    public Task DeleteAsync(string name, IReadOnlyCollection<string> ids, CancellationToken cancellationToken = default)
    {
        if (_collections.TryGetValue(name, out var collection))
        {
            collection.Delete(record => ids.Contains(record.Id, StringComparer.Ordinal));
        }

        return Task.CompletedTask;
    }

    public Task DeleteAsync(string name, VectorFilter filter, CancellationToken cancellationToken = default)
    {
        if (_collections.TryGetValue(name, out var collection))
        {
            collection.Delete(record => filter.Matches(record.Id, record.Metadata));
        }

        return Task.CompletedTask;
    }

    public Task DeleteCollectionAsync(string name, CancellationToken cancellationToken = default)
    {
        _collections.TryRemove(name, out _);
        return Task.CompletedTask;
    }

    private static double Cosine(ReadOnlyMemory<float> left, ReadOnlyMemory<float> right)
    {
        var a = left.Span;
        var b = right.Span;
        double dot = 0, leftNorm = 0, rightNorm = 0;
        for (var i = 0; i < a.Length; i++)
        {
            dot += a[i] * b[i];
            leftNorm += a[i] * a[i];
            rightNorm += b[i] * b[i];
        }

        return leftNorm == 0 || rightNorm == 0 ? 0 : dot / (Math.Sqrt(leftNorm) * Math.Sqrt(rightNorm));
    }

    private sealed class Collection(int dimension)
    {
        private readonly Lock _lock = new();
        private readonly Dictionary<string, VectorRecord> _records = new(StringComparer.Ordinal);

        public int Dimension { get; } = dimension;

        public void Upsert(IReadOnlyList<VectorRecord> records)
        {
            lock (_lock)
            {
                foreach (var record in records)
                {
                    _records[record.Id] = record;
                }
            }
        }

        public List<VectorSearchHit> Search(ReadOnlyMemory<float> vector, int topK, VectorFilter? filter)
        {
            lock (_lock)
            {
                return _records.Values
                    .Where(record => filter == null || filter.IsEmpty || filter.Matches(record.Id, record.Metadata))
                    .Select(record => new VectorSearchHit(record.Id, (float)Cosine(vector, record.Vector), record.Metadata))
                    .OrderByDescending(hit => hit.Score)
                    .Take(topK)
                    .ToList();
            }
        }

        public void Delete(Func<VectorRecord, bool> predicate)
        {
            lock (_lock)
            {
                foreach (var id in _records.Values.Where(predicate).Select(record => record.Id).ToList())
                {
                    _records.Remove(id);
                }
            }
        }
    }
}
