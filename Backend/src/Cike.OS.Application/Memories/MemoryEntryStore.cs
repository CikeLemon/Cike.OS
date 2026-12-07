using Cike.OS.Domain.Shared.Enums;
using Cike.OS.Memory;

namespace Cike.OS.Application.Memories;

/// <summary>
/// 记忆条目的读写入口（供运行时与召回使用）：真相在关系库，每次改动后同步向量索引。
/// </summary>
public class MemoryEntryStore(
    IRepository<MemoryEntry, long> entries,
    IMemoryVectorIndex vectorIndex) : IMemoryEntryStore, IScopedDependency
{
    public async Task<List<MemoryEntryView>> GetActiveAsync(string userId, CancellationToken ct = default)
    {
        using (entries.BeginAsNoTracking())
        {
            var list = await entries.ToListAsync(
                entries.GetQueryable().Where(x => x.UserId == userId && x.Status == MemoryEntryStatus.Active), ct);
            return list.Adapt<List<MemoryEntryView>>();
        }
    }

    public async Task<List<MemoryEntryView>> GetByIdsAsync(IReadOnlyCollection<long> ids, CancellationToken ct = default)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        using (entries.BeginAsNoTracking())
        {
            var list = await entries.ToListAsync(entries.GetQueryable().Where(x => ids.Contains(x.Id)), ct);
            return list.Adapt<List<MemoryEntryView>>();
        }
    }

    public async Task ApplyAsync(string userId, long sourceConversationId, IReadOnlyList<MemoryChange> changes, CancellationToken ct = default)
    {
        var ids = changes.Where(x => x.Id is not null).Select(x => x.Id!.Value).ToList();
        var existing = (await entries.ToListAsync(entries.WithDetails(x => x.Revisions).Where(x => ids.Contains(x.Id)), ct)).ToDictionary(x => x.Id);

        var added = new List<MemoryEntry>();
        var rewritten = new List<MemoryEntry>();
        var retiredIds = new List<long>();

        foreach (var change in changes)
        {
            switch (change.Action)
            {
                case MemoryRevisionAction.Add:
                    added.Add(MemoryEntry.Create(userId, change.Type, change.Content, change.Importance, sourceConversationId));
                    break;
                case MemoryRevisionAction.Update when existing.TryGetValue(change.Id!.Value, out var entry):
                    entry.Rewrite(change.Type, change.Content, change.Importance, sourceConversationId);
                    rewritten.Add(entry);
                    break;
                case MemoryRevisionAction.Retire when existing.TryGetValue(change.Id!.Value, out var entry):
                    entry.Retire();
                    rewritten.Add(entry);
                    retiredIds.Add(entry.Id);
                    break;
            }
        }

        if (added.Count > 0)
        {
            await entries.InsertManyAsync(added, cancellationToken: ct);
        }

        if (rewritten.Count > 0)
        {
            await entries.UpdateManyAsync(rewritten, cancellationToken: ct);
        }

        // 作废的条目连同它的修订记录一起软删；修订前的内容仍留在库里
        if (retiredIds.Count > 0)
        {
            await entries.DeleteManyAsync(rewritten.Where(x => retiredIds.Contains(x.Id)).ToList(), cancellationToken: ct);
        }

        await vectorIndex.UpsertAsync(userId, added.Concat(rewritten.Where(x => !retiredIds.Contains(x.Id))).Adapt<List<MemoryEntryView>>(), ct);
        await vectorIndex.DeleteAsync(retiredIds, ct);
    }

    public async Task MarkUsedAsync(IReadOnlyCollection<long> usedIds, DateTime usedAt, IReadOnlyCollection<long> toSleep, CancellationToken ct = default)
    {
        if (usedIds.Count > 0)
        {
            var used = await entries.GetListAsync(x => usedIds.Contains(x.Id), "Id asc", ct);
            foreach (var entry in used)
            {
                entry.MarkUsed(entry.Importance + 1, usedAt);
            }

            await entries.UpdateManyAsync(used, cancellationToken: ct);
        }

        if (toSleep.Count > 0)
        {
            var sleeping = await entries.GetListAsync(x => toSleep.Contains(x.Id), "Id asc", ct);
            foreach (var entry in sleeping)
            {
                entry.Sleep();
            }

            await entries.UpdateManyAsync(sleeping, cancellationToken: ct);
        }
    }
}
