using Cike.OS.Application.Conversations.Runtime;
using Cike.OS.Runtime;

namespace Cike.OS.Application.Conversations;

/// <summary>
/// 对话运行时的后台事件：处理一条助手消息；消息处理完成后触发记忆抽取；会话删除后清理磁盘文件。
/// 后台事件里没有请求上下文，租户要从事件里带过来的 Id 显式恢复。
/// </summary>
public class ConversationRuntimeEventHandler(
    IRepository<ConversationMessage, long> messages,
    IReadOnlyRepository<Conversation, long> conversations,
    IConversationProcessor processor,
    IConversationFileStorage fileStorage,
    ILocalEventBus eventBus,
    ICurrentTenant currentTenant)
{
    [LocalEventHandler]
    public async Task ProcessAsync(ProcessMessageEvent evt, CancellationToken ct = default)
    {
        using var _ = currentTenant.Change(evt.TenantId);

        // 后台事件可能在发送消息的事务提交之前就开始消费：等这条消息真正可见再处理
        ConversationMessage? message = null;
        for (var attempt = 0; message is null && attempt < 50; attempt++)
        {
            message = await messages.FindAsync(evt.MessageId, ct);
            if (message is null)
            {
                await Task.Delay(100, ct);
            }
        }

        if (message is null)
        {
            return;
        }

        await processor.ProcessAsync(evt.MessageId, evt.Decision, ct);

        message = await messages.GetAsync(evt.MessageId, ct);
        if (message?.Status == ConversationMessageStatus.Completed)
        {
            var conversationId = message.ConversationId;
            await eventBus.PublishAsync(new MessageCompletedEvent(evt.TenantId, await OwnerOfAsync(conversationId, ct), conversationId,
                message.Id, message.ModelProviderId, message.ModelName), ct);
        }
    }

    [LocalEventHandler]
    public Task DeleteFilesAsync(ConversationDeletedEvent evt, CancellationToken ct = default) =>
        fileStorage.DeleteConversationAsync(evt.StoragePaths, ct);

    /// <summary>会话属于创建它的用户；记忆条目按字符串用户 Id 归属。</summary>
    private async Task<string> OwnerOfAsync(long conversationId, CancellationToken ct) =>
        (await conversations.ToListAsync(conversations.GetQueryable().Where(x => x.Id == conversationId).Select(x => (long?)x.CreatedBy), ct))
        .FirstOrDefault()?.ToString() ?? string.Empty;
}
