using Cike.Core.DependencyInjection;
using Cike.OS.Vector;

namespace Cike.OS.Memory;

/// <summary>向量召回：把查询变成向量，在该用户的记忆里取最相近的若干条，再从关系库读回条目。</summary>
public sealed class VectorMemoryRecall(MemoryVectorIndex index, IMemoryEntryStore entryStore)
    : IMemoryRecall, IScopedDependency
{
    public async Task<List<MemoryEntryView>> RecallAsync(string userId, string query, int topK, CancellationToken ct = default)
    {
        // 这个用户还没有任何记忆时不必调用向量服务
        if ((await entryStore.GetActiveAsync(userId, ct)).Count == 0)
        {
            return [];
        }

        var vectors = await index.EmbedAsync([query], ct);
        var hits = await index.SearchAsync(userId, vectors[0], topK, ct);
        return await entryStore.GetByIdsAsync(hits.Select(x => long.Parse(x.Id)).ToList(), ct);
    }
}