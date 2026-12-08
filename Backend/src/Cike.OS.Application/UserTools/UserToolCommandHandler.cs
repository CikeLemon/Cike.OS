using Cike.OS.Application.UserTools.Commands;

namespace Cike.OS.Application.UserTools;

public class UserToolCommandHandler(
    IRepository<UserTool, long> userTools,
    IReadOnlyRepository<UserToolPackage, long> userToolPackages,
    IReadOnlyRepository<Tool, long> tools,
    ICurrentUser currentUser,
    IUserToolCacheService userToolCache)
{
    [LocalEventHandler]
    public async Task UpdateAsync(UpdateUserToolCommand command, CancellationToken ct = default)
    {
        var userId = currentUser.Id ?? throw new UserFriendlyException("无法识别当前用户。");
        var (tool, install, existing) = await ValidateAsync(userId, command, ct);

        // 启用是纯开关，后端不校验必填参数是否有值：缺值只影响安装时的默认启用状态与前端开关的引导弹窗。
        if (existing is null)
        {
            var created = UserTool.Create(userId, install.Id, tool.Id, command.Dto.Enabled, command.Dto.Values);
            await userTools.InsertAsync(created, cancellationToken: ct);
            await userToolCache.SetAsync(created.Adapt<UserToolCacheModel>(), ct);
            return;
        }

        existing.Update(command.Dto.Enabled, command.Dto.Values);
        await userTools.UpdateAsync(existing, cancellationToken: ct);
        await userToolCache.SetAsync(existing.Adapt<UserToolCacheModel>(), ct);
    }

    [LocalEventHandler]
    public async Task RefreshCacheAsync(RefreshUserToolCacheCommand command, CancellationToken ct = default)
    {
        await userToolCache.ClearAsync(ct);

        List<UserTool> all;
        using (userTools.BeginAsNoTracking())
        {
            all = await userTools.GetListAsync(ct);
        }

        await userToolCache.SetListAsync(all.Adapt<List<UserToolCacheModel>>(), ct);
    }

    /// <summary>
    /// 跨聚合校验：工具存在、参数编码在其定义内、所属工具包已被当前用户安装；
    /// 顺带返回写入要用的工具、安装记录与可能为空的既有状态行（安装之后新增的工具还没有行）。
    /// </summary>
    private async Task<(Tool Tool, UserToolPackage Install, UserTool? Existing)> ValidateAsync(
        string userId, UpdateUserToolCommand command, CancellationToken ct)
    {
        var tool = await tools.FindAsync(command.ToolId, ct) ?? throw new UserFriendlyException("工具不存在。");

        var unknown = command.Dto.Values.Keys.FirstOrDefault(code => tool.Parameters.All(p => p.Code != code));
        if (unknown is not null)
        {
            throw new UserFriendlyException($"工具「{tool.Name}」没有编码为「{unknown}」的参数。");
        }

        var install = (await userToolPackages.GetListAsync(
                x => x.UserId == userId && x.ToolPackageId == tool.ToolPackageId, "Id asc", ct))
            .FirstOrDefault() ?? throw new UserFriendlyException("请先安装这个工具所属的工具包。");

        var existing = (await userTools.GetListAsync(x => x.UserId == userId && x.ToolId == command.ToolId, "Id asc", ct))
            .FirstOrDefault();

        return (tool, install, existing);
    }
}
