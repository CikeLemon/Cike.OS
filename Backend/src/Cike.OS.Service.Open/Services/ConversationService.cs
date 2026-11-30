using Cike.AspNetCore.MinimalAPIs;
using Cike.AspNetCore.MinimalAPIs.EndpointFilters;
using Cike.Contracts.EntityDtos;
using Cike.EventBus.Local;
using Cike.OS.Application.Conversations.Commands;
using Cike.OS.Application.Conversations.Queries;
using Cike.OS.Application.Contracts.Conversations.Dtos;
using Cike.OS.Runtime;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace Cike.OS.Service.Open.Services;

/// <summary>
/// 会话端点：创建 / 发送 / 重新生成三条返回 SSE（流结束后由端点发布 Finish 落库），其余为 JSON。
/// </summary>
[AutoValidation]
public class ConversationService : MinimalApiServiceBase
{
    public async Task<Ok<PagedResultDto<ConversationItemDto>>> GetPagedListAsync(
        [FromServices] ILocalEventBus eventBus,
        [AsParameters] PagedAndSortedResultRequest paging,
        CancellationToken cancellationToken = default)
    {
        var query = new GetConversationPagedListQuery(paging);
        await eventBus.PublishAsync(query, cancellationToken);
        return TypedResults.Ok(query.Result ?? new PagedResultDto<ConversationItemDto>(0, []));
    }

    [MinimalApiRoute("/api/v1/Conversations/{id}/Messages", httpMethods: ["GET"])]
    public async Task<Results<Ok<List<ConversationMessageItemDto>>, NotFound>> GetMessagesAsync(
        [FromServices] ILocalEventBus eventBus,
        long id,
        long? before = null,
        int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var query = new GetConversationMessagesQuery(id, before, pageSize);
        await eventBus.PublishAsync(query, cancellationToken);
        return query.Result == null ? TypedResults.NotFound() : TypedResults.Ok(query.Result);
    }

    [MinimalApiRoute("/api/v1/Conversations", httpMethods: ["Post"])]
    public async Task CreateAsync(
        [FromServices] ILocalEventBus eventBus,
        [FromServices] ConversationSseWriter writer,
        [FromServices] IVectorIndexer vectorIndexer,
        CreateConversationDto dto,
        HttpContext httpContext,
        CancellationToken cancellationToken = default)
    {
        var command = new CreateConversationCommand(dto);
        await eventBus.PublishAsync(command, cancellationToken);
        await writer.WriteAsync(
            httpContext,
            new { conversationId = command.ConversationId, title = command.Title, messageId = command.TurnId },
            command.Run!,
            (status, error) => eventBus.PublishAsync(new FinishConversationTurnCommand(command.TurnId, status, error, command.Run!.State.ResponseMessages, command.Run.State.ToolDurations, command.Run.State.Summary), cancellationToken),
            vectorIndexer,
            cancellationToken);
    }

    [MinimalApiRoute("/api/v1/Conversations/{id}/Messages", httpMethods: ["Post"])]
    public async Task SendMessageAsync(
        [FromServices] ILocalEventBus eventBus,
        [FromServices] ConversationSseWriter writer,
        [FromServices] IVectorIndexer vectorIndexer,
        long id,
        SendConversationMessageDto dto,
        HttpContext httpContext,
        CancellationToken cancellationToken = default)
    {
        var command = new SendMessageCommand(id, dto);
        await eventBus.PublishAsync(command, cancellationToken);
        await writer.WriteAsync(
            httpContext,
            new { conversationId = id, messageId = command.TurnId },
            command.Run!,
            (status, error) => eventBus.PublishAsync(new FinishConversationTurnCommand(command.TurnId, status, error, command.Run!.State.ResponseMessages, command.Run.State.ToolDurations, command.Run.State.Summary), cancellationToken),
            vectorIndexer,
            cancellationToken);
    }

    [MinimalApiRoute("/api/v1/Conversations/{id}/Messages/{messageId}/Regenerate", httpMethods: ["Post"])]
    public async Task RegenerateMessageAsync(
        [FromServices] ILocalEventBus eventBus,
        [FromServices] ConversationSseWriter writer,
        [FromServices] IVectorIndexer vectorIndexer,
        long id,
        long messageId,
        HttpContext httpContext,
        CancellationToken cancellationToken = default)
    {
        var command = new RegenerateConversationMessageCommand(id, messageId);
        await eventBus.PublishAsync(command, cancellationToken);
        await writer.WriteAsync(
            httpContext,
            new { conversationId = id, messageId = command.TurnId },
            command.Run!,
            (status, error) => eventBus.PublishAsync(new FinishConversationTurnCommand(command.TurnId, status, error, command.Run!.State.ResponseMessages, command.Run.State.ToolDurations, command.Run.State.Summary), cancellationToken),
            vectorIndexer,
            cancellationToken);
    }

    public async Task<Ok> UpdateAsync(
        [FromServices] ILocalEventBus eventBus,
        long id,
        UpdateConversationDto dto,
        CancellationToken cancellationToken = default)
    {
        await eventBus.PublishAsync(new UpdateConversationCommand(id, dto), cancellationToken);
        return TypedResults.Ok();
    }

    public async Task<Ok> DeleteAsync(
        [FromServices] ILocalEventBus eventBus,
        long id,
        CancellationToken cancellationToken = default)
    {
        await eventBus.PublishAsync(new DeleteConversationCommand(id), cancellationToken);
        return TypedResults.Ok();
    }
}

/// <summary>会话文件端点：任意类型上传（multipart）与按 Id 读取（只允许上传者）。</summary>
public class ConversationFileService : MinimalApiServiceBase
{
    [DisableAntiforgery]
    [MinimalApiRoute("/api/v1/Conversations/Files/Upload", httpMethods: ["Post"])]
    public async Task<Ok<ConversationFileUploadResultDto>> UploadAsync(
        [FromServices] ILocalEventBus eventBus,
        IFormFile file,
        CancellationToken cancellationToken = default)
    {
        await using var content = file.OpenReadStream();
        var command = new UploadConversationFileCommand(content, file.FileName, file.ContentType);
        await eventBus.PublishAsync(command, cancellationToken);
        return TypedResults.Ok(command.Result!);
    }

    [MinimalApiRoute("/api/v1/Conversations/Files/{fileId}", httpMethods: ["GET"])]
    public async Task<IResult> GetAsync(
        [FromServices] ILocalEventBus eventBus,
        [FromServices] IConversationFileStorage storage,
        long fileId,
        CancellationToken cancellationToken = default)
    {
        var query = new GetConversationFileQuery(fileId);
        await eventBus.PublishAsync(query, cancellationToken);
        if (query.Result == null)
        {
            return Results.NotFound();
        }

        var stream = storage.Open(query.Result.StoragePath);
        return Results.Stream(stream, query.Result.MimeType, fileDownloadName: query.Result.Name);
    }
}
