using Cike.AspNetCore.MinimalAPIs;
using Cike.AspNetCore.MinimalAPIs.EndpointFilters;
using Cike.Contracts.EntityDtos;
using Cike.EventBus.Local;
using Cike.OS.Application.Contracts.Memories.Dtos;
using Cike.OS.Application.Memories.Commands;
using Cike.OS.Application.Memories.Queries;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace Cike.OS.Service.Open.Services;

/// <summary>记忆条目端点：PagedList 给记忆管理页，GetById 给编辑表单回填，其余为写侧用例。</summary>
[AutoValidation]
public class MemoryEntryService : MinimalApiServiceBase
{
    public async Task<Ok<PagedResultDto<MemoryEntryItemDto>>> GetPagedListAsync(
        [FromServices] ILocalEventBus eventBus,
        [AsParameters] GetMemoryEntryPagedListRequestDto dto,
        CancellationToken cancellationToken = default)
    {
        var query = new GetMemoryEntryPagedListQuery(dto);
        await eventBus.PublishAsync(query, cancellationToken);
        return TypedResults.Ok(query.Result ?? new PagedResultDto<MemoryEntryItemDto>(0, []));
    }

    public async Task<Results<Ok<MemoryEntryDetailDto>, NotFound>> GetAsync(
        [FromServices] ILocalEventBus eventBus,
        long id,
        CancellationToken cancellationToken = default)
    {
        var query = new GetMemoryEntryDetailQuery(id);
        await eventBus.PublishAsync(query, cancellationToken);
        return query.Result == null ? TypedResults.NotFound() : TypedResults.Ok(query.Result);
    }

    public async Task<Ok<long>> CreateAsync(
        [FromServices] ILocalEventBus eventBus,
        CreateMemoryEntryDto dto,
        CancellationToken cancellationToken = default)
    {
        var command = new CreateMemoryEntryCommand(dto);
        await eventBus.PublishAsync(command, cancellationToken);
        return TypedResults.Ok(command.Id);
    }

    public async Task<Ok> UpdateAsync(
        [FromServices] ILocalEventBus eventBus,
        long id,
        UpdateMemoryEntryDto dto,
        CancellationToken cancellationToken = default)
    {
        await eventBus.PublishAsync(new UpdateMemoryEntryCommand(id, dto), cancellationToken);
        return TypedResults.Ok();
    }

    public async Task<Ok> DeleteAsync(
        [FromServices] ILocalEventBus eventBus,
        long id,
        CancellationToken cancellationToken = default)
    {
        await eventBus.PublishAsync(new DeleteMemoryEntryCommand(id), cancellationToken);
        return TypedResults.Ok();
    }
}
