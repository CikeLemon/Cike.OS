using Cike.AspNetCore.MinimalAPIs;
using Cike.EventBus.Local;
using Cike.OS.Application.Contracts.ToolPackages.Dtos;
using Cike.OS.Application.ToolPackages.Commands;
using Cike.OS.Application.ToolPackages.Queries;

namespace Cike.OS.Service.Open.Services;

[AutoValidation]
public class ToolPackageService : MinimalApiServiceBase
{
    public async Task<Ok<PagedResultDto<ToolPackageItemDto>>> GetPagedListAsync(
        [FromServices] ILocalEventBus eventBus,
        string? keyword,
        [AsParameters] PagedAndSortedResultRequest paging,
        CancellationToken ct = default)
    {
        var query = new GetToolPackagePagedListQuery(keyword, paging);
        await eventBus.PublishAsync(query, ct);
        return TypedResults.Ok(query.Result!);
    }

    public async Task<Results<Ok<ToolPackageDetailDto>, NotFound>> GetAsync(
        [FromServices] ILocalEventBus eventBus,
        long id,
        CancellationToken ct = default)
    {
        var query = new GetToolPackageDetailQuery(id);
        await eventBus.PublishAsync(query, ct);
        return query.Result is null ? TypedResults.NotFound() : TypedResults.Ok(query.Result);
    }

    public async Task<Ok<long>> CreateAsync(
        [FromServices] ILocalEventBus eventBus,
        CreateToolPackageDto dto,
        CancellationToken ct = default)
    {
        var command = new CreateToolPackageCommand(dto);
        await eventBus.PublishAsync(command, ct);
        return TypedResults.Ok(command.Id);
    }

    public async Task<Ok> UpdateAsync(
        [FromServices] ILocalEventBus eventBus,
        long id,
        UpdateToolPackageDto dto,
        CancellationToken ct = default)
    {
        await eventBus.PublishAsync(new UpdateToolPackageCommand(id, dto), ct);
        return TypedResults.Ok();
    }

    public async Task<Ok> DeleteAsync(
        [FromServices] ILocalEventBus eventBus,
        long id,
        CancellationToken ct = default)
    {
        await eventBus.PublishAsync(new DeleteToolPackageCommand(id), ct);
        return TypedResults.Ok();
    }
}
