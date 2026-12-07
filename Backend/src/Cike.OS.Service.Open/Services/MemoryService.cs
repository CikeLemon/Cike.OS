using Cike.AspNetCore.MinimalAPIs;
using Cike.EventBus.Local;
using Cike.OS.Application.Memories.Commands;
using Cike.OS.Application.Memories.Queries;

namespace Cike.OS.Service.Open.Services;

/// <summary>记忆条目的端点：当前用户查看、编辑、删除自己的记忆。</summary>
[AutoValidation]
public class MemoryService : MinimalApiServiceBase
{
    public async Task<Ok<PagedResultDto<MemoryEntryItemDto>>> GetPagedListAsync(
        [FromServices] ILocalEventBus eventBus,
        MemoryType? type,
        string? keyword,
        [AsParameters] PagedAndSortedResultRequest paging,
        CancellationToken ct = default)
    {
        var query = new GetMemoryEntryPagedListQuery(type, keyword, paging);
        await eventBus.PublishAsync(query, ct);
        return TypedResults.Ok(query.Result!);
    }

    public async Task<Ok> UpdateAsync(
        [FromServices] ILocalEventBus eventBus,
        long id,
        UpdateMemoryEntryDto dto,
        CancellationToken ct = default)
    {
        await eventBus.PublishAsync(new UpdateMemoryEntryCommand(id, dto), ct);
        return TypedResults.Ok();
    }

    public async Task<Ok> DeleteAsync(
        [FromServices] ILocalEventBus eventBus,
        long id,
        CancellationToken ct = default)
    {
        await eventBus.PublishAsync(new DeleteMemoryEntryCommand(id), ct);
        return TypedResults.Ok();
    }
}
