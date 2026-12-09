namespace Cike.OS.Service.Open.Services;

[AutoValidation]
public class ConversationService : MinimalApiServiceBase
{
    public async Task<Ok<SendMessageResultDto>> CreateAsync(
        [FromServices] ILocalEventBus eventBus,
        SendMessageDto dto,
        CancellationToken ct = default)
    {
        var command = new CreateConversationCommand(dto);
        await eventBus.PublishAsync(command, ct);
        return TypedResults.Ok(command.Result!);
    }

    [MinimalApiRoute("/api/v1/Conversations/{id}/SendMessage")]
    public async Task<Ok<SendMessageResultDto>> SendMessageAsync(
        [FromServices] ILocalEventBus eventBus,
        long id,
        SendMessageDto dto,
        CancellationToken ct = default)
    {
        var command = new SendMessageCommand(id, dto);
        await eventBus.PublishAsync(command, ct);
        return TypedResults.Ok(command.Result!);
    }

    [DisableAntiforgery]
    public async Task<Results<Ok<List<ConversationFileDto>>, BadRequest>> UploadConversationFileAsync(
        [FromServices] ILocalEventBus localEventBus,
        IFormFileCollection files,
        long? conversationId,
        CancellationToken cancellationToken = default)
    {
        var command = new UploadConversationFileCommand(files, conversationId);
        await localEventBus.PublishAsync(command, cancellationToken);
        return TypedResults.Ok(command.Result);
    }

    public async Task<Ok<PagedResultDto<ConversationItemDto>>> GetPagedListAsync(
        [FromServices] ILocalEventBus eventBus,
        string? keyword,
        [AsParameters] PagedAndSortedResultRequest paging,
        CancellationToken ct = default)
    {
        var query = new GetConversationPagedListQuery(keyword, paging);
        await eventBus.PublishAsync(query, ct);
        return TypedResults.Ok(query.Result!);
    }

    public async Task<Results<Ok<ConversationDetailDto>, NotFound>> GetAsync(
        [FromServices] ILocalEventBus eventBus,
        long id,
        CancellationToken ct = default)
    {
        var query = new GetConversationDetailQuery(id);
        await eventBus.PublishAsync(query, ct);
        return query.Result is null ? TypedResults.NotFound() : TypedResults.Ok(query.Result);
    }

    public async Task<Ok> UpdateAsync(
        [FromServices] ILocalEventBus eventBus,
        long id,
        UpdateConversationDto dto,
        CancellationToken ct = default)
    {
        await eventBus.PublishAsync(new UpdateConversationCommand(id, dto), ct);
        return TypedResults.Ok();
    }

    public async Task<Ok> DeleteAsync(
        [FromServices] ILocalEventBus eventBus,
        long id,
        CancellationToken ct = default)
    {
        await eventBus.PublishAsync(new DeleteConversationCommand(id), ct);
        return TypedResults.Ok();
    }
}
