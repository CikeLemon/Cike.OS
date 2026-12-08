using Cike.Core.DependencyInjection;
using Cike.MultiTenancy;
using Cike.OS.Caching.Models;

namespace Cike.OS.Caching.Internals;

internal class UserToolCacheService : BaseCacheService<UserToolCacheModel>, IUserToolCacheService, IScopedDependency
{
    private readonly ICurrentTenant _currentTenant;
    private readonly IMultilevelCacheClient _cache;

    private string UserIdListKey(string userId) => $"UserToolIdList:{_currentTenant.Id}:{userId}";

    public UserToolCacheService(IMultilevelCacheClient multilevelCacheClient, ICurrentTenant currentTenant) : base(multilevelCacheClient, currentTenant)
    {
        _currentTenant = currentTenant;
        _cache = multilevelCacheClient;
    }

    public override async Task SetListAsync(IEnumerable<UserToolCacheModel> models, CancellationToken cancellationToken = default)
    {
        var list = models.ToList();
        await base.SetListAsync(list, cancellationToken);

        foreach (var group in list.GroupBy(m => m.UserId))
        {
            await MergeUserIdListAsync(group.Key, group.Select(m => m.Id), cancellationToken);
        }
    }

    public async Task<List<UserToolCacheModel>> GetByUserIdAsync(string userId, CancellationToken cancellationToken = default)
    {
        var ids = await _cache.GetAsync<List<long>>(UserIdListKey(userId));
        if (ids is null or { Count: 0 })
        {
            return [];
        }

        var models = await _cache.GetListAsync<UserToolCacheModel>(ids.Select(id => id.ToString()).ToArray());
        return models.Where(e => e != null).ToList()!;
    }

    public override async Task RemoveRangeAsync(IEnumerable<long> ids, CancellationToken cancellationToken = default)
    {
        var idList = ids.ToList();

        // 先查出待删条目的 UserId，用于清理各用户的索引
        var models = await _cache.GetListAsync<UserToolCacheModel>(idList.Select(id => id.ToString()).ToArray());
        var userToolMap = models
            .Where(e => e != null)
            .GroupBy(e => e!.UserId)
            .ToDictionary(g => g.Key, g => g.Select(e => e!.Id).ToHashSet());

        await base.RemoveRangeAsync(idList, cancellationToken);

        foreach (var (userId, removedIds) in userToolMap)
        {
            await RemoveFromUserIdListAsync(userId, removedIds, cancellationToken);
        }
    }

    private async Task MergeUserIdListAsync(string userId, IEnumerable<long> ids, CancellationToken cancellationToken = default)
    {
        var key = UserIdListKey(userId);
        var existing = await _cache.GetAsync<List<long>>(key) ?? [];
        foreach (var id in ids)
        {
            if (!existing.Contains(id))
                existing.Add(id);
        }
        await _cache.SetAsync(key, existing);
    }

    private async Task RemoveFromUserIdListAsync(string userId, HashSet<long> idsToRemove, CancellationToken cancellationToken = default)
    {
        var key = UserIdListKey(userId);
        var existing = await _cache.GetAsync<List<long>>(key);
        if (existing is null or { Count: 0 })
            return;

        existing.RemoveAll(id => idsToRemove.Contains(id));
        await _cache.SetAsync(key, existing);
    }
}
