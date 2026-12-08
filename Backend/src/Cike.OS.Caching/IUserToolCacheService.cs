using Cike.OS.Caching.Models;

namespace Cike.OS.Caching;

public interface IUserToolCacheService : ICacheService<UserToolCacheModel>
{
    /// <summary>按用户取他全部的用户工具条目（启用与否都返回，由调用方按 Enabled 过滤）。</summary>
    Task<List<UserToolCacheModel>> GetByUserIdAsync(string userId, CancellationToken cancellationToken = default);
}
