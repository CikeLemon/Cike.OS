using Cike.OS.Application.UserToolPackages.Queries;

namespace Cike.OS.Application.UserToolPackages;

public class UserToolPackageQueryHandler(
    IReadOnlyRepository<UserToolPackage, long> userToolPackages,
    IReadOnlyRepository<UserTool, long> userTools,
    IReadOnlyRepository<ToolPackage, long> toolPackages,
    IReadOnlyRepository<Tool, long> tools,
    ICurrentUser currentUser)
{
    [LocalEventHandler]
    public async Task GetPagedListAsync(GetUserToolPackagePagedListQuery query, CancellationToken ct = default)
    {
        var userId = currentUser.Id ?? throw new UserFriendlyException("无法识别当前用户。");

        using (userToolPackages.BeginAsNoTracking())
        {
            // 关键字落在工具包字段上，先把命中的包 Id 取回来再作为安装记录的分页条件（跨表分页见 Backend/AGENTS.md）。
            List<long>? matchedPackageIds = null;
            var keyword = query.Keyword;
            if (!string.IsNullOrEmpty(keyword))
            {
                matchedPackageIds = await toolPackages.ToListAsync(
                    toolPackages.GetQueryable()
                        .Where(p => p.Name.Contains(keyword) || p.Code.Contains(keyword))
                        .Select(p => p.Id), ct);
            }

            Expression<Func<UserToolPackage, bool>> predicate = matchedPackageIds is null
                ? x => x.UserId == userId
                : x => x.UserId == userId && matchedPackageIds.Contains(x.ToolPackageId);

            var (total, records) = await userToolPackages.GetPagedListAsync(query.Paging, predicate, ct);
            var items = records.Adapt<List<UserToolPackageItemDto>>();

            var packageIds = records.Select(x => x.ToolPackageId).ToList();
            var recordIds = records.Select(x => x.Id).ToList();

            var packages = (await toolPackages.ToListAsync(
                    toolPackages.GetQueryable()
                        .Where(p => packageIds.Contains(p.Id))
                        .Select(p => new { p.Id, p.Icon, p.Code, p.Name, p.Description }), ct))
                .ToDictionary(p => p.Id);

            var toolCounts = (await tools.ToListAsync(
                    tools.GetQueryable().Where(t => packageIds.Contains(t.ToolPackageId)).Select(t => t.ToolPackageId), ct))
                .GroupBy(x => x)
                .ToDictionary(g => g.Key, g => g.Count());

            var enabledCounts = (await userTools.ToListAsync(
                    userTools.GetQueryable()
                        .Where(u => recordIds.Contains(u.UserToolPackageId) && u.Enabled)
                        .Select(u => u.UserToolPackageId), ct))
                .GroupBy(x => x)
                .ToDictionary(g => g.Key, g => g.Count());

            for (var i = 0; i < items.Count; i++)
            {
                var record = records[i];
                if (packages.TryGetValue(record.ToolPackageId, out var package))
                {
                    items[i].Icon = package.Icon;
                    items[i].Code = package.Code;
                    items[i].Name = package.Name;
                    items[i].Description = package.Description;
                }

                items[i].ToolCount = toolCounts.GetValueOrDefault(record.ToolPackageId);
                items[i].EnabledCount = enabledCounts.GetValueOrDefault(record.Id);
            }

            query.Result = new PagedResultDto<UserToolPackageItemDto>(total, items);
        }
    }

    [LocalEventHandler]
    public async Task GetDetailAsync(GetUserToolPackageDetailQuery query, CancellationToken ct = default)
    {
        var userId = currentUser.Id ?? throw new UserFriendlyException("无法识别当前用户。");

        using (userToolPackages.BeginAsNoTracking())
        {
            var install = await userToolPackages.FindAsync(query.Id, ct);
            if (install is null || install.UserId != userId)
            {
                return;
            }

            var package = await toolPackages.FindAsync(install.ToolPackageId, ct);
            if (package is null)
            {
                return;
            }

            var dto = install.Adapt<UserToolPackageDetailDto>();
            dto.Icon = package.Icon;
            dto.Code = package.Code;
            dto.Name = package.Name;
            dto.Description = package.Description;

            // 包内全部工具都要出现：安装之后新增的工具没有记录，即未启用（判定式见 docs/adr/0002）。
            var packageTools = await tools.GetListAsync(t => t.ToolPackageId == install.ToolPackageId, "Name asc", ct);
            var states = (await userTools.GetListAsync(u => u.UserToolPackageId == install.Id, "Id asc", ct))
                .ToDictionary(u => u.ToolId);

            dto.Tools = packageTools.Select(tool =>
            {
                states.TryGetValue(tool.Id, out var state);
                var item = tool.Adapt<UserToolItemDto>();
                item.ToolId = tool.Id;
                item.Enabled = state?.Enabled ?? false;
                item.Values = state?.Values ?? [];
                return item;
            }).ToList();

            query.Result = dto;
        }
    }

    [LocalEventHandler]
    public async Task GetInstallablePagedListAsync(GetInstallableToolPackagePagedListQuery query, CancellationToken ct = default)
    {
        var userId = currentUser.Id ?? throw new UserFriendlyException("无法识别当前用户。");

        using (toolPackages.BeginAsNoTracking())
        {
            var installed = await userToolPackages.ToListAsync(
                userToolPackages.GetQueryable().Where(x => x.UserId == userId).Select(x => x.ToolPackageId), ct);

            var keyword = query.Keyword;
            var (total, packages) = await toolPackages.GetPagedListAsync(query.Paging,
                p => !installed.Contains(p.Id) && (keyword == null || p.Name.Contains(keyword) || p.Code.Contains(keyword)), ct);

            var items = packages.Adapt<List<InstallableToolPackageItemDto>>();
            var packageIds = packages.Select(p => p.Id).ToList();
            var toolCounts = (await tools.ToListAsync(
                    tools.GetQueryable().Where(t => packageIds.Contains(t.ToolPackageId)).Select(t => t.ToolPackageId), ct))
                .GroupBy(x => x)
                .ToDictionary(g => g.Key, g => g.Count());

            for (var i = 0; i < items.Count; i++)
            {
                items[i].ToolPackageId = packages[i].Id;
                items[i].ToolCount = toolCounts.GetValueOrDefault(packages[i].Id);
            }

            query.Result = new PagedResultDto<InstallableToolPackageItemDto>(total, items);
        }
    }

    [LocalEventHandler]
    public async Task GetInstallableDetailAsync(GetInstallableToolPackageDetailQuery query, CancellationToken ct = default)
    {
        var userId = currentUser.Id ?? throw new UserFriendlyException("无法识别当前用户。");

        using (toolPackages.BeginAsNoTracking())
        {
            var package = await toolPackages.FindAsync(query.ToolPackageId, ct);
            if (package is null)
            {
                return;
            }

            if (await userToolPackages.AnyAsync(x => x.UserId == userId && x.ToolPackageId == query.ToolPackageId, ct))
            {
                return;
            }

            var packageTools = await tools.GetListAsync(t => t.ToolPackageId == query.ToolPackageId, "Name asc", ct);

            var dto = package.Adapt<InstallableToolPackageDetailDto>();
            dto.ToolPackageId = package.Id;
            dto.ToolCount = packageTools.Count;

            // 参数定义在 JSON 列里，SQL 侧过滤不了，取回后在内存里挑出声明了参数的工具。
            dto.Tools = packageTools
                .Where(t => t.Parameters.Count > 0)
                .Select(tool =>
                {
                    var item = tool.Adapt<InstallableToolItemDto>();
                    item.ToolId = tool.Id;
                    return item;
                })
                .ToList();

            query.Result = dto;
        }
    }
}
