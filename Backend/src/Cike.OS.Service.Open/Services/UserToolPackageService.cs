using Cike.AspNetCore.MinimalAPIs;
using Cike.EventBus.Local;
using Cike.OS.Application.Contracts.UserToolPackages.Dtos;
using Cike.OS.Application.UserToolPackages.Commands;
using Cike.OS.Application.UserToolPackages.Queries;

namespace Cike.OS.Service.Open.Services;

/// <summary>当前用户的已安装工具包：安装、卸载、列表、详情，以及安装弹窗用的候选清单。数据一律按当前用户隔离。</summary>
[AutoValidation]
public class UserToolPackageService : MinimalApiServiceBase
{
    public async Task<Ok<PagedResultDto<UserToolPackageItemDto>>> GetPagedListAsync(
        [FromServices] ILocalEventBus eventBus,
        string? keyword,
        [AsParameters] PagedAndSortedResultRequest paging,
        CancellationToken ct = default)
    {
        var query = new GetUserToolPackagePagedListQuery(keyword, paging);
        await eventBus.PublishAsync(query, ct);
        return TypedResults.Ok(query.Result!);
    }

    /// <summary>id 是安装记录的 Id；返回包信息与我在该包内每个工具的状态。</summary>
    public async Task<Results<Ok<UserToolPackageDetailDto>, NotFound>> GetAsync(
        [FromServices] ILocalEventBus eventBus,
        long id,
        CancellationToken ct = default)
    {
        var query = new GetUserToolPackageDetailQuery(id);
        await eventBus.PublishAsync(query, ct);
        return query.Result is null ? TypedResults.NotFound() : TypedResults.Ok(query.Result);
    }

    /// <summary>安装弹窗第一步：当前用户尚未安装的工具包。</summary>
    public async Task<Ok<PagedResultDto<InstallableToolPackageItemDto>>> GetInstallablePagedListAsync(
        [FromServices] ILocalEventBus eventBus,
        string? keyword,
        [AsParameters] PagedAndSortedResultRequest paging,
        CancellationToken ct = default)
    {
        var query = new GetInstallableToolPackagePagedListQuery(keyword, paging);
        await eventBus.PublishAsync(query, ct);
        return TypedResults.Ok(query.Result!);
    }

    /// <summary>安装弹窗第二步：包信息 + 包内声明了参数的工具。已安装或不存在时 404。</summary>
    public async Task<Results<Ok<InstallableToolPackageDetailDto>, NotFound>> GetInstallableDetailAsync(
        [FromServices] ILocalEventBus eventBus,
        long toolPackageId,
        CancellationToken ct = default)
    {
        var query = new GetInstallableToolPackageDetailQuery(toolPackageId);
        await eventBus.PublishAsync(query, ct);
        return query.Result is null ? TypedResults.NotFound() : TypedResults.Ok(query.Result);
    }

    public async Task<Ok<long>> InstallAsync(
        [FromServices] ILocalEventBus eventBus,
        InstallUserToolPackageDto dto,
        CancellationToken ct = default)
    {
        var command = new InstallUserToolPackageCommand(dto);
        await eventBus.PublishAsync(command, ct);
        return TypedResults.Ok(command.Id);
    }

    /// <summary>卸载：id 是安装记录的 Id，连带清掉该包下我的全部工具状态与参数值。</summary>
    public async Task<Ok> DeleteAsync(
        [FromServices] ILocalEventBus eventBus,
        long id,
        CancellationToken ct = default)
    {
        await eventBus.PublishAsync(new UninstallUserToolPackageCommand(id), ct);
        return TypedResults.Ok();
    }
}
