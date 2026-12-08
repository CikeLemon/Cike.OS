using Cike.OS.Application.SkillPackages;
using Cike.OS.Application.Tools.Commands;

namespace Cike.OS.Application.Tools;

public class ToolCommandHandler(
    IRepository<Tool, long> tools,
    IReadOnlyRepository<ToolPackage, long> toolPackages,
    IRepository<UserTool, long> userTools,
    ISkillPackageStorage skillPackageStorage,
    ICurrentTenant currentTenant,
    IToolCacheService toolCache,
    IUserToolCacheService userToolCache)
{
    [LocalEventHandler]
    public async Task CreateAsync(CreateToolCommand command, CancellationToken ct = default)
    {
        var dto = command.Dto;
        await ValidateAsync(dto.ToolPackageId, dto.Code, dto.Name, null, ct);

        var tool = Tool.Create(dto.ToolPackageId, dto.Code, dto.Name, dto.Description, dto.Type, dto.Parameters, dto.Setting, dto.RequiresApproval);
        await tools.InsertAsync(tool, cancellationToken: ct);
        command.Id = tool.Id;
        await toolCache.SetAsync(tool.Adapt<ToolCacheModel>(), ct);
    }

    [LocalEventHandler]
    public async Task UpdateAsync(UpdateToolCommand command, CancellationToken ct = default)
    {
        var dto = command.Dto;
        var tool = await tools.GetAsync(command.Id, ct);

        if (dto.Type != tool.Type)
        {
            throw new UserFriendlyException("工具类型不可修改。");
        }

        await ValidateAsync(tool.ToolPackageId, tool.Code, dto.Name, command.Id, ct);

        var replacedDirectory = tool.SkillPackageDirectory;
        tool.Update(dto.Name, dto.Description, dto.Parameters, dto.Setting, dto.RequiresApproval);
        await tools.UpdateAsync(tool, cancellationToken: ct);
        await toolCache.SetAsync(tool.Adapt<ToolCacheModel>(), ct);

        if (replacedDirectory is not null && replacedDirectory != tool.SkillPackageDirectory)
        {
            await skillPackageStorage.DeleteAsync(replacedDirectory, ct);
        }
    }

    [LocalEventHandler]
    public async Task DeleteAsync(DeleteToolCommand command, CancellationToken ct = default)
    {
        var tool = await tools.GetAsync(command.Id, ct);

        // 连带软删的各用户启用记录：先取出 id，删库后据此清它们在各用户索引下的缓存
        var affectedUserToolIds = await userTools.ToListAsync(
            userTools.GetQueryable().Where(x => x.ToolId == command.Id).Select(x => x.Id), ct);

        await tools.DeleteAsync(tool, cancellationToken: ct);

        // 工具没了，各用户对它的启用状态与参数值一并软删（spec 0002：不阻止删除）。
        await userTools.ExecuteDeleteAsync(x => x.ToolId == command.Id, ct);

        await toolCache.RemoveAsync(command.Id, ct);
        if (affectedUserToolIds.Count > 0)
        {
            await userToolCache.RemoveRangeAsync(affectedUserToolIds, ct);
        }

        if (tool.SkillPackageDirectory is not null)
        {
            await skillPackageStorage.DeleteAsync(tool.SkillPackageDirectory, ct);
        }
    }

    [LocalEventHandler]
    public async Task UploadSkillPackageAsync(UploadSkillPackageCommand command, CancellationToken ct = default)
    {
        ToolCodeRules.EnsureValid(command.ToolCode, "工具编码");

        var packageCode = (await toolPackages.ToListAsync(
                toolPackages.GetQueryable().Where(x => x.Id == command.ToolPackageId).Select(x => x.Code), ct))
            .FirstOrDefault() ?? throw new UserFriendlyException("工具包不存在。");

        if (await tools.AnyAsync(x => x.Id != command.ExcludeToolId && x.Code == command.ToolCode, ct))
        {
            throw new UserFriendlyException($"工具编码「{command.ToolCode}」已被其他工具占用。");
        }

        command.Directory = await skillPackageStorage.SaveAsync(currentTenant.Id, packageCode, command.ToolCode, command.Stream, command.Length, ct);
    }

    [LocalEventHandler]
    public async Task RefreshCacheAsync(RefreshToolCacheCommand command, CancellationToken ct = default)
    {
        await toolCache.ClearAsync(ct);

        List<Tool> all;
        using (tools.BeginAsNoTracking())
        {
            all = await tools.GetListAsync(ct);
        }

        await toolCache.SetListAsync(all.Adapt<List<ToolCacheModel>>(), ct);
    }

    private async Task ValidateAsync(long toolPackageId, string code, string name, long? excludeId, CancellationToken ct)
    {
        var duplicates = await tools.ToListAsync(
            tools.GetQueryable()
                .Where(x => x.Id != excludeId && (x.Code == code || (x.ToolPackageId == toolPackageId && x.Name == name)))
                .Select(x => new { CodeHit = x.Code == code, NameHit = x.Name == name }), ct);

        if (duplicates.Any(x => x.CodeHit)) throw new UserFriendlyException($"工具编码「{code}」已存在。");
        if (duplicates.Any(x => x.NameHit)) throw new UserFriendlyException($"同一工具包下已存在名为「{name}」的工具。");

        if (await toolPackages.GetCountAsync(x => x.Id == toolPackageId, ct) == 0)
        {
            throw new UserFriendlyException("工具包不存在。");
        }
    }
}
