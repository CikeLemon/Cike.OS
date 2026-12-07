using Cike.OS.Application.ConversationMessages.Commands;
using Cike.OS.Application.Conversations.Runtime;
using Cike.OS.Domain.Entities;
using Cike.OS.Runtime;
using Microsoft.Extensions.AI;

namespace Cike.OS.Application.ConversationMessages;

/// <summary>助手消息的写用例：停止、对等待确认的工具调用做出决定。</summary>
public class ConversationMessageCommandHandler(
    IRepository<ConversationMessage, long> messages,
    IReadOnlyRepository<ConversationMessageEvent, long> events,
    IReadOnlyRepository<Conversation, long> conversations,
    IConversationProcessor processor,
    ILocalEventBus eventBus,
    ICurrentUser currentUser)
{
    private string UserId => currentUser.Id ?? throw new UserFriendlyException("当前没有登录用户。");

    [LocalEventHandler]
    public async Task CancelAsync(CancelMessageCommand command, CancellationToken ct = default)
    {
        var message = await FindOwnedAsync(command.Id, ct);
        if (message.Status == ConversationMessageStatus.InProgress)
        {
            processor.Cancel(message.Id);
        }
    }

    [LocalEventHandler]
    public async Task DecideToolCallAsync(DecideToolCallCommand command, CancellationToken ct = default)
    {
        var message = await FindOwnedAsync(command.Id, ct);
        if (message.Status != ConversationMessageStatus.WaitingApproval)
        {
            throw new UserFriendlyException("这条回复没有在等待确认的工具调用。");
        }

        // 后台处理失败时用户看不到原因，所以在这里就确认模型确实发出过这次调用、且它还没有结果
        var stored = await events.ToListAsync(events.GetQueryable().Where(x => x.ConversationMessageId == message.Id), ct);
        var pending = PendingCallIds(stored);
        if (!pending.Contains(command.Dto.CallId))
        {
            throw new UserFriendlyException("这次工具调用不存在或已经处理过了。");
        }

        // 交给后台带着用户的决定继续处理
        await eventBus.PublishAsync(new ProcessMessageEvent(message.TenantId, message.Id,
            new ToolCallDecision(command.Dto.CallId, command.Dto.Approved)), ct);
    }

    /// <summary>模型已经发出、但还没有结果的工具调用。</summary>
    private static HashSet<string> PendingCallIds(IReadOnlyList<ConversationMessageEvent> stored)
    {
        var calls = stored.SelectMany(x => x.Contents.OfType<FunctionCallContent>()).Select(x => x.CallId).ToHashSet(StringComparer.Ordinal);
        foreach (var result in stored.SelectMany(x => x.Contents.OfType<FunctionResultContent>()))
        {
            calls.Remove(result.CallId);
        }

        return calls;
    }

    private async Task<ConversationMessage> FindOwnedAsync(long id, CancellationToken ct)
    {
        var message = await messages.FindAsync(id, ct);
        if (message is null || await conversations.GetCountAsync(x => x.Id == message.ConversationId && x.UserId == UserId, ct) == 0)
        {
            throw new UserFriendlyException("消息不存在。");
        }

        return message;
    }
}
