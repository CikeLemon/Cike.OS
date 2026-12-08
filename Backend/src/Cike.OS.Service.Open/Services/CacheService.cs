using Cike.AspNetCore.MinimalAPIs;
using Cike.EventBus.Local;
using Cike.OS.Application.ModelProviders.Commands;
using Cike.OS.Application.Tools.Commands;
using Cike.OS.Application.UserTools.Commands;

namespace Cike.OS.Service.Open.Services;

/// <summary>
/// 缓存维护：把模型提供方 / 工具 / 用户工具三类从库里全量重灌进缓存。
/// 读只认缓存、不回库，所以部署后（缓存是空的）或 Redis 被清空 / 重启后，手动调这个接口把缓存喂饱。
/// </summary>
public class CacheService : MinimalApiServiceBase
{
    /// <summary>刷新全量缓存：依次触发三个模块各自的刷新命令。</summary>
    [MinimalApiRoute("/api/v1/Cache/Refresh", "POST")]
    public async Task<Ok> RefreshAsync(
        [FromServices] ILocalEventBus eventBus,
        CancellationToken ct = default)
    {
        await eventBus.PublishAsync(new RefreshModelProviderCacheCommand(), ct);
        await eventBus.PublishAsync(new RefreshToolCacheCommand(), ct);
        await eventBus.PublishAsync(new RefreshUserToolCacheCommand(), ct);
        return TypedResults.Ok();
    }
}
