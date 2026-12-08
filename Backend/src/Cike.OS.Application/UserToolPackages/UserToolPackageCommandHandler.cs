using Cike.OS.Application.UserToolPackages.Commands;

namespace Cike.OS.Application.UserToolPackages;

public class UserToolPackageCommandHandler(
    IRepository<UserToolPackage, long> userToolPackages,
    IRepository<UserTool, long> userTools,
    IReadOnlyRepository<ToolPackage, long> toolPackages,
    IReadOnlyRepository<Tool, long> tools,
    ICurrentUser currentUser,
    IUserToolCacheService userToolCache)
{
    [LocalEventHandler]
    public async Task InstallAsync(InstallUserToolPackageCommand command, CancellationToken ct = default)
    {
        var userId = currentUser.Id ?? throw new UserFriendlyException("无法识别当前用户。");
        var dto = command.Dto;

        var packageTools = await ValidateAsync(userId, dto, ct);

        var install = UserToolPackage.Create(userId, dto.ToolPackageId);
        await userToolPackages.InsertAsync(install, cancellationToken: ct);

        // 整包安装：包内当时的每个工具各写一条记录；缺必填参数的工具不启用（spec 0002）。
        var submitted = dto.Tools.ToDictionary(x => x.ToolId, x => (IDictionary<string, string>)x.Values);
        var rows = packageTools.Select(tool =>
        {
            submitted.TryGetValue(tool.Id, out var values);
            var enabled = !UserToolParameterRules.HasMissingRequired(tool.Parameters, values);
            return UserTool.Create(userId, install.Id, tool.Id, enabled, values);
        }).ToList();

        await userTools.InsertManyAsync(rows, cancellationToken: ct);
        command.Id = install.Id;
        await userToolCache.SetListAsync(rows.Adapt<List<UserToolCacheModel>>(), ct);
    }

    [LocalEventHandler]
    public async Task UninstallAsync(UninstallUserToolPackageCommand command, CancellationToken ct = default)
    {
        var userId = currentUser.Id ?? throw new UserFriendlyException("无法识别当前用户。");

        var install = await userToolPackages.FindAsync(command.Id, ct);
        if (install is null || install.UserId != userId)
        {
            throw new UserFriendlyException("安装记录不存在。");
        }

        // 两个聚合根不做级联，卸载时显式清掉该安装记录下的全部用户工具记录（docs/adr/0002）。
        var rows = await userTools.GetListAsync(x => x.UserToolPackageId == install.Id, "Id asc", ct);
        await userTools.DeleteManyAsync(rows, cancellationToken: ct);
        await userToolPackages.DeleteAsync(install, cancellationToken: ct);
        await userToolCache.RemoveRangeAsync(rows.Select(x => x.Id), ct);
    }

    /// <summary>安装的跨聚合校验：包存在、未重复安装、提交的工具属于该包且参数编码在其定义内；顺带返回建记录要用的包内工具。</summary>
    private async Task<List<Tool>> ValidateAsync(string userId, InstallUserToolPackageDto dto, CancellationToken ct)
    {
        if (await toolPackages.GetCountAsync(x => x.Id == dto.ToolPackageId, ct) == 0)
        {
            throw new UserFriendlyException("工具包不存在。");
        }

        if (await userToolPackages.AnyAsync(x => x.UserId == userId && x.ToolPackageId == dto.ToolPackageId, ct))
        {
            throw new UserFriendlyException("这个工具包已经安装过了。");
        }

        var packageTools = await tools.GetListAsync(x => x.ToolPackageId == dto.ToolPackageId, "Name asc", ct);
        var byId = packageTools.ToDictionary(x => x.Id);

        foreach (var submitted in dto.Tools)
        {
            if (!byId.TryGetValue(submitted.ToolId, out var tool))
            {
                throw new UserFriendlyException("提交了不属于这个工具包的工具。");
            }

            var unknown = submitted.Values.Keys.FirstOrDefault(code => tool.Parameters.All(p => p.Code != code));
            if (unknown is not null)
            {
                throw new UserFriendlyException($"工具「{tool.Name}」没有编码为「{unknown}」的参数。");
            }
        }

        return packageTools;
    }
}
