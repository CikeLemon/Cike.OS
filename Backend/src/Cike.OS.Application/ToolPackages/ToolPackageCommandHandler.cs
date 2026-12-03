using Cike.OS.Application.ToolPackages.Commands;

namespace Cike.OS.Application.ToolPackages;

public class ToolPackageCommandHandler(
    IRepository<ToolPackage, long> toolPackages,
    IReadOnlyRepository<Tool, long> tools)
{
    [LocalEventHandler]
    public async Task CreateAsync(CreateToolPackageCommand command, CancellationToken ct = default)
    {
        var dto = command.Dto;
        await ValidateAsync(dto.Code, dto.Name, null, ct);

        var package = ToolPackage.Create(dto.Code, dto.Name, dto.Description, dto.Icon);
        await toolPackages.InsertAsync(package, cancellationToken: ct);
        command.Id = package.Id;
    }

    [LocalEventHandler]
    public async Task UpdateAsync(UpdateToolPackageCommand command, CancellationToken ct = default)
    {
        var dto = command.Dto;
        await ValidateAsync(null, dto.Name, command.Id, ct);

        var package = await toolPackages.GetAsync(command.Id, ct);
        package.Update(dto.Name, dto.Description, dto.Icon);
        await toolPackages.UpdateAsync(package, cancellationToken: ct);
    }

    [LocalEventHandler]
    public async Task DeleteAsync(DeleteToolPackageCommand command, CancellationToken ct = default)
    {
        var package = await toolPackages.GetAsync(command.Id, ct);

        if (await tools.GetCountAsync(x => x.ToolPackageId == command.Id, ct) > 0)
        {
            throw new UserFriendlyException("工具包下还有工具，请先清空后再删除。");
        }

        await toolPackages.DeleteAsync(package, cancellationToken: ct);
    }

    private async Task ValidateAsync(string? code, string name, long? excludeId, CancellationToken ct)
    {
        var duplicates = await toolPackages.ToListAsync(
            toolPackages.GetQueryable()
                .Where(x => x.Id != excludeId && ((code != null && x.Code == code) || x.Name == name))
                .Select(x => new { CodeHit = x.Code == code, NameHit = x.Name == name }), ct);

        if (duplicates.Any(x => x.CodeHit)) throw new UserFriendlyException($"工具包编码「{code}」已存在。");
        if (duplicates.Any(x => x.NameHit)) throw new UserFriendlyException($"工具包名称「{name}」已存在。");
    }
}
