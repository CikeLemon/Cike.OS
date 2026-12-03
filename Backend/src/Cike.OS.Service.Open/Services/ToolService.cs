using Cike.AspNetCore.MinimalAPIs;
using Cike.EventBus.Local;
using Cike.OS.Application.Contracts.Tools.Dtos;
using Cike.OS.Application.Tools.Commands;
using Cike.OS.Application.Tools.Queries;

namespace Cike.OS.Service.Open.Services;

[AutoValidation]
public class ToolService : MinimalApiServiceBase
{
    public async Task<Ok<List<ToolItemDto>>> GetListAsync(
        [FromServices] ILocalEventBus eventBus,
        long toolPackageId,
        CancellationToken ct = default)
    {
        var query = new GetToolListQuery(toolPackageId);
        await eventBus.PublishAsync(query, ct);
        return TypedResults.Ok(query.Result!);
    }

    public async Task<Results<Ok<ToolDetailDto>, NotFound>> GetAsync(
        [FromServices] ILocalEventBus eventBus,
        long id,
        CancellationToken ct = default)
    {
        var query = new GetToolDetailQuery(id);
        await eventBus.PublishAsync(query, ct);
        return query.Result is null ? TypedResults.NotFound() : TypedResults.Ok(query.Result);
    }

    public async Task<Ok<long>> CreateAsync(
        [FromServices] ILocalEventBus eventBus,
        CreateToolDto dto,
        CancellationToken ct = default)
    {
        var command = new CreateToolCommand(dto);
        await eventBus.PublishAsync(command, ct);
        return TypedResults.Ok(command.Id);
    }

    public async Task<Ok> UpdateAsync(
        [FromServices] ILocalEventBus eventBus,
        long id,
        UpdateToolDto dto,
        CancellationToken ct = default)
    {
        await eventBus.PublishAsync(new UpdateToolCommand(id, dto), ct);
        return TypedResults.Ok();
    }

    public async Task<Ok> DeleteAsync(
        [FromServices] ILocalEventBus eventBus,
        long id,
        CancellationToken ct = default)
    {
        await eventBus.PublishAsync(new DeleteToolCommand(id), ct);
        return TypedResults.Ok();
    }

    [DisableAntiforgery]
    public async Task<Ok<SkillPackageUploadResultDto>> UploadSkillPackageAsync(
        [FromServices] ILocalEventBus eventBus,
        IFormFile file,
        long toolPackageId,
        string toolCode,
        long? excludeToolId = null,
        CancellationToken ct = default)
    {
        await using var stream = file.OpenReadStream();
        var command = new UploadSkillPackageCommand(toolPackageId, toolCode, excludeToolId, stream, file.Length);
        await eventBus.PublishAsync(command, ct);
        return TypedResults.Ok(new SkillPackageUploadResultDto { Directory = command.Directory });
    }
}
