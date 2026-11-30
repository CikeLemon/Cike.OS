using Cike.Auth.Caching;
using Cike.OS.Tools.Caching.Models;

namespace Cike.OS.Tools.Caching;

public interface IToolCacheService : ICacheService<ToolCacheModel>
{
    public Task<List<ToolCacheModel>> GetByToolPackageIdAsync(long toolPackageId, CancellationToken cancellationToken);
}
