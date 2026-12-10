using Cike.AspNetCore.MinimalAPIs;
using Cike.EventBus.Local;
using Cike.OS.Application.Contracts.ModelProviders.Dtos;
using Cike.OS.Application.ModelProviders.Commands;
using Cike.OS.Application.ModelProviders.Queries;

namespace Cike.OS.Service.Open.Services;

[AutoValidation]
public class ModelProviderService : MinimalApiServiceBase
{
    public async Task<Ok<PagedResultDto<ModelProviderItemDto>>> GetPagedListAsync(
        [FromServices] ILocalEventBus eventBus,
        string? keyword,
        [AsParameters] PagedAndSortedResultRequest paging,
        CancellationToken ct = default)
    {
        var query = new GetModelProviderPagedListQuery(keyword, paging);
        await eventBus.PublishAsync(query, ct);
        return TypedResults.Ok(query.Result!);
    }

    public async Task<Results<Ok<ModelProviderDetailDto>, NotFound>> GetAsync(
        [FromServices] ILocalEventBus eventBus,
        long id,
        CancellationToken ct = default)
    {
        var query = new GetModelProviderDetailQuery(id);
        await eventBus.PublishAsync(query, ct);
        return query.Result is null ? TypedResults.NotFound() : TypedResults.Ok(query.Result);
    }

    public async Task<Ok<long>> CreateAsync(
        [FromServices] ILocalEventBus eventBus,
        CreateModelProviderDto dto,
        CancellationToken ct = default)
    {
        var command = new CreateModelProviderCommand(dto);
        await eventBus.PublishAsync(command, ct);
        return TypedResults.Ok(command.Id);
    }

    public async Task<Ok> UpdateAsync(
        [FromServices] ILocalEventBus eventBus,
        long id,
        UpdateModelProviderDto dto,
        CancellationToken ct = default)
    {
        await eventBus.PublishAsync(new UpdateModelProviderCommand(id, dto), ct);
        return TypedResults.Ok();
    }

    public async Task<Ok> DeleteAsync(
        [FromServices] ILocalEventBus eventBus,
        long id,
        CancellationToken ct = default)
    {
        await eventBus.PublishAsync(new DeleteModelProviderCommand(id), ct);
        return TypedResults.Ok();
    }

    public async Task<Ok<List<string>>> PullModelsAsync(
        [FromServices] ILocalEventBus eventBus,
        PullModelsDto dto,
        CancellationToken ct = default)
    {
        var command = new PullModelsCommand(dto);
        await eventBus.PublishAsync(command, ct);
        return TypedResults.Ok(command.Result);
    }

    public async Task<Ok<List<ModelProviderOptionItemDto>>> GetModelOptionListAsync(
        [FromServices] ILocalEventBus eventBus,
        CancellationToken ct = default)
    {
        var query = new GetModelOptionListQuery();
        await eventBus.PublishAsync(query, ct);
        return TypedResults.Ok(query.Result!);
    }
}
