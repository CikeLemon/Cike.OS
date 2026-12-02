using Cike.Core.DependencyInjection;
using System.Collections.Concurrent;

namespace Cike.OS.Vector;

/// <summary>进程内余弦实现：测试与无 Milvus 的开发环境用，不跨进程。</summary>
public sealed class InMemoryVectorStore : IVectorStore, IScopedDependency
{
    private sealed class Collection(int dimension)
    {
        public int Dimension { get; } = dimension;

        public ConcurrentDictionary<long, (float[] Vector, IReadOnlyDictionary<string, long> Fields)> Rows { get; } = new();
    }

    private readonly ConcurrentDictionary<string, Collection> _collections = new(StringComparer.Ordinal);

    public Task EnsureCollectionAsync(string name, int dimension, CancellationToken cancellationToken = default)
    {
        _collections.AddOrUpdate(name, _ => new Collection(dimension), (_, existing) => existing);
        return Task.CompletedTask;
    }

    public Task UpsertAsync(string name, IReadOnlyList<VectorRecord> records, CancellationToken cancellationToken = default)
    {
        if (records.Count == 0)
        {
            return Task.CompletedTask;
        }

        var collection = _collections.GetOrAdd(name, _ => new Collection(records[0].Vector.Length));
        foreach (var record in records)
        {
            collection.Rows[record.Id] = (record.Vector.ToArray(), record.Fields);
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<VectorSearchHit>> SearchAsync(
        string name,
        ReadOnlyMemory<float> vector,
        int topK,
        VectorFilter? filter = null,
        CancellationToken cancellationToken = default)
    {
        if (!_collections.TryGetValue(name, out var collection))
        {
            return Task.FromResult<IReadOnlyList<VectorSearchHit>>([]);
        }

        var query = vector.ToArray();
        var hits = collection.Rows
            .Where(x => Matches(x.Value.Fields, filter))
            .Select(x => new VectorSearchHit(x.Key, Cosine(query, x.Value.Vector)))
            .OrderByDescending(x => x.Score)
            .Take(topK)
            .ToList();

        return Task.FromResult<IReadOnlyList<VectorSearchHit>>(hits);
    }

    public Task DeleteAsync(string name, IReadOnlyList<long> ids, CancellationToken cancellationToken = default)
    {
        if (_collections.TryGetValue(name, out var collection))
        {
            foreach (var id in ids)
            {
                collection.Rows.TryRemove(id, out _);
            }
        }

        return Task.CompletedTask;
    }

    public Task DeleteByFilterAsync(string name, VectorFilter filter, CancellationToken cancellationToken = default)
    {
        if (_collections.TryGetValue(name, out var collection))
        {
            foreach (var key in collection.Rows.Where(x => Matches(x.Value.Fields, filter)).Select(x => x.Key).ToList())
            {
                collection.Rows.TryRemove(key, out _);
            }
        }

        return Task.CompletedTask;
    }

    public Task DeleteCollectionAsync(string name, CancellationToken cancellationToken = default)
    {
        _collections.TryRemove(name, out _);
        return Task.CompletedTask;
    }

    private static bool Matches(IReadOnlyDictionary<string, long> fields, VectorFilter? filter)
    {
        if (filter == null)
        {
            return true;
        }

        foreach (var (key, value) in filter.MustEqual)
        {
            if (!fields.TryGetValue(key, out var actual) || actual != value)
            {
                return false;
            }
        }

        if (filter.MaxField != null && filter.MaxValue != null
            && fields.TryGetValue(filter.MaxField, out var number) && number > filter.MaxValue)
        {
            return false;
        }

        return true;
    }

    private static float Cosine(float[] a, float[] b)
    {
        if (a.Length != b.Length)
        {
            return 0;
        }

        float dot = 0, normA = 0, normB = 0;
        for (var i = 0; i < a.Length; i++)
        {
            dot += a[i] * b[i];
            normA += a[i] * a[i];
            normB += b[i] * b[i];
        }

        return normA == 0 || normB == 0 ? 0 : dot / (MathF.Sqrt(normA) * MathF.Sqrt(normB));
    }
}
