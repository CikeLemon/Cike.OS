using Cike.OS.Caching.Models;

namespace Cike.OS.Caching;

public interface IToolCacheService : ICacheService<ToolCacheModel>
{
    public Task<List<ToolCacheModel>> GetByToolPackageIdsAsync(IEnumerable<long> toolPackageIds, CancellationToken cancellationToken = default);
}
