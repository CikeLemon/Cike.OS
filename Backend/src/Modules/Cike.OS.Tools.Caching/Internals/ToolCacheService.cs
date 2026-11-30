using Cike.Core.DependencyInjection;
using Cike.OS.Tools.Caching.Models;

namespace Cike.OS.Tools.Caching.Internals;

internal class ToolCacheService : BaseCacheService<ToolCacheModel>, IToolCacheService, ISingletonDependency
{
    private readonly ICurrentTenant _currentTenant;
    private readonly IMultilevelCacheClient _cache;

    private string ToolPackageIdListKey(long toolPackageId) => $"ToolPackageToolIdList:{_currentTenant.Id}:{toolPackageId}";

    public ToolCacheService(IMultilevelCacheClient multilevelCacheClient, ICurrentTenant currentTenant) : base(multilevelCacheClient, currentTenant)
    {
        _currentTenant = currentTenant;
        _cache = multilevelCacheClient;
    }

    public override async Task SetListAsync(IEnumerable<ToolCacheModel> models, CancellationToken cancellationToken = default)
    {
        var list = models.ToList();
        await base.SetListAsync(list, cancellationToken);

        var grouped = list.GroupBy(m => m.ToolPackageId);
        foreach (var group in grouped)
        {
            await MergeToolPackageToolIdListAsync(group.Key, group.Select(m => m.Id), cancellationToken);
        }
    }

    public async Task<List<ToolCacheModel>> GetByToolPackageIdAsync(long toolPackageId, CancellationToken cancellationToken = default)
    {
        var key = ToolPackageIdListKey(toolPackageId);
        var toolIds = await _cache.GetAsync<List<long>>(key);
        if (toolIds is null or { Count: 0 })
            return [];

        var models = await _cache.GetListAsync<ToolCacheModel>(toolIds.Select(id => id.ToString()).ToArray());
        return models.Where(e => e != null).ToList()!;
    }

    public override async Task RemoveRangeAsync(IEnumerable<long> ids, CancellationToken cancellationToken = default)
    {
        var idList = ids.ToList();

        // 先查出待删工具的 ToolPackageId，用于清理包索引
        var models = await _cache.GetListAsync<ToolCacheModel>(idList.Select(id => id.ToString()).ToArray());
        var packageToolMap = models
            .Where(e => e != null)
            .GroupBy(e => e!.ToolPackageId)
            .ToDictionary(g => g.Key, g => g.Select(e => e!.Id).ToHashSet());

        await base.RemoveRangeAsync(idList, cancellationToken);

        foreach (var (packageId, removedIds) in packageToolMap)
        {
            await RemoveFromToolPackageToolIdListAsync(packageId, removedIds, cancellationToken);
        }
    }

    private async Task MergeToolPackageToolIdListAsync(long toolPackageId, IEnumerable<long> toolIds, CancellationToken cancellationToken = default)
    {
        var key = ToolPackageIdListKey(toolPackageId);
        var existing = await _cache.GetAsync<List<long>>(key) ?? [];
        foreach (var id in toolIds)
        {
            if (!existing.Contains(id))
                existing.Add(id);
        }
        await _cache.SetAsync(key, existing);
    }

    private async Task RemoveFromToolPackageToolIdListAsync(long toolPackageId, HashSet<long> idsToRemove, CancellationToken cancellationToken = default)
    {
        var key = ToolPackageIdListKey(toolPackageId);
        var existing = await _cache.GetAsync<List<long>>(key);
        if (existing is null or { Count: 0 })
            return;

        existing.RemoveAll(id => idsToRemove.Contains(id));
        await _cache.SetAsync(key, existing);
    }
}
