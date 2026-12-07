using System.Net.ServerSentEvents;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Cike.AspNetCore.MinimalAPIs;
using Cike.EventBus.Local;
using Cike.OS.Application.ConversationMessages.Commands;
using Cike.OS.Application.ConversationMessages.Queries;
using Cike.OS.Application.Contracts.ConversationMessages.Dtos;
using Cike.OS.Domain.Shared;
using Cike.OS.Domain.Shared.Enums;
using Cike.OS.Domain.Shared.Json;
using Cike.OS.Runtime;

namespace Cike.OS.Service.Open.Services;

/// <summary>助手消息的端点：已保存事件的读取、实时通知流、停止、工具确认。</summary>
[AutoValidation]
public class ConversationMessageService : MinimalApiServiceBase
{
    public async Task<Results<Ok<List<ConversationMessageEventItemDto>>, NotFound>> GetEventsAsync(
        [FromServices] ILocalEventBus eventBus,
        long id,
        CancellationToken ct = default)
    {
        var query = new GetMessageEventsQuery(id);
        await eventBus.PublishAsync(query, ct);
        return query.Result is null ? TypedResults.NotFound() : TypedResults.Ok(query.Result);
    }

    /// <summary>
    /// 实时通知流：文字增量、已保存的事件、状态变化。from 是客户端已经收到的最后一个通知序号，
    /// 断线重连时带上它就能补齐中间错过的通知；消息不属于当前用户时返回 404。
    /// </summary>
    public async Task<IResult> GetStreamAsync(
        [FromServices] ILocalEventBus eventBus,
        [FromServices] IConversationEventNotifier notifier,
        long id,
        int? from = null,
        CancellationToken ct = default)
    {
        var query = new GetMessageEventsQuery(id);
        await eventBus.PublishAsync(query, ct);
        if (query.Result is null)
        {
            return TypedResults.NotFound();
        }

        return TypedResults.ServerSentEvents(NotificationsAsync(notifier, id, from ?? 0, query.Result, query.Status, ct));
    }

    [MinimalApiRoute("/api/v1/ConversationMessages/{id}/Cancel")]
    public async Task<Ok> CancelAsync(
        [FromServices] ILocalEventBus eventBus,
        long id,
        CancellationToken ct = default)
    {
        await eventBus.PublishAsync(new CancelMessageCommand(id), ct);
        return TypedResults.Ok();
    }

    [MinimalApiRoute("/api/v1/ConversationMessages/{id}/DecideToolCall")]
    public async Task<Ok> DecideToolCallAsync(
        [FromServices] ILocalEventBus eventBus,
        long id,
        DecideToolCallDto dto,
        CancellationToken ct = default)
    {
        await eventBus.PublishAsync(new DecideToolCallCommand(id, dto), ct);
        return TypedResults.Ok();
    }

    /// <summary>
    /// 先推送这条消息已经保存的事件，再持续推送处理过程中产生的新通知。
    /// 处理已经结束（完成、失败、取消或等待用户确认）时推送完已有事件就结束，不让连接一直挂着。
    /// </summary>
    private static async IAsyncEnumerable<SseItem<string>> NotificationsAsync(
        IConversationEventNotifier notifier,
        long messageId,
        int afterSequence,
        List<ConversationMessageEventItemDto> existing,
        ConversationMessageStatus status,
        [EnumeratorCancellation] CancellationToken ct = default)
    {
        foreach (var item in existing)
        {
            yield return new SseItem<string>(JsonSerializer.Serialize(item, JsonHelper.WebOptions), "event");
        }

        if (status != ConversationMessageStatus.InProgress)
        {
            yield break;
        }

        await foreach (var notification in notifier.Subscribe(messageId, afterSequence, ct))
        {
            yield return new SseItem<string>(notification.Json, notification.Type.ToString().ToLowerInvariant());
        }
    }
}
