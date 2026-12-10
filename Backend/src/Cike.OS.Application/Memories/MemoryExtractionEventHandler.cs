using Cike.OS.Application.Conversations;
using Cike.OS.Memory;
using Cike.OS.Runtime;

namespace Cike.OS.Application.Memories;

/// <summary>
/// 一轮对话结束后抽取记忆：把这一轮的对话和用户现有记忆交给模型，得出要新增、改写、作废的条目并落库。
/// 后台事件里没有请求上下文，租户从事件里带过来的 Id 显式恢复。
/// </summary>
public class MemoryExtractionEventHandler(
    IReadOnlyRepository<ConversationMessageEvent, long> events,
    IReadOnlyRepository<ConversationMessage, long> messages,
    IReadOnlyRepository<ModelProvider, long> modelProviders,
    IMemoryEntryStore entryStore,
    IMemoryExtractor extractor,
    IChatClientFactory chatClientFactory,
    ICurrentTenant currentTenant)
{
    [LocalEventHandler]
    public async Task ExtractAsync(MessageCompletedEvent evt, CancellationToken ct = default)
    {
        using var _ = currentTenant.Change(evt.TenantId);

        // 这个事件在处理结束时就发出了，而处理过程的最后几条消息可能还没提交：等「已完成」的状态可见后再读，否则会漏掉助手的回复
        for (var attempt = 0; attempt < 50; attempt++)
        {
            if ((await messages.FindAsync(evt.MessageId, ct))?.Status == ConversationMessageStatus.Completed)
            {
                break;
            }

            await Task.Delay(100, ct);
        }

        var messageEvents = await events.ToListAsync(
            events.GetQueryable().Where(x => x.ConversationMessageId == evt.MessageId).OrderBy(x => x.CreatedAt).ThenBy(x => x.Id), ct);
        var transcript = string.Join(Environment.NewLine, messageEvents.Select(x =>
            $"{(x.Role == ChatRole.User ? "用户" : "助手")}：{string.Join(" ", x.Contents.OfType<TextContent>().Select(c => c.Text))}"));

        if (string.IsNullOrWhiteSpace(transcript))
        {
            return;
        }

        var provider = await modelProviders.GetAsync(evt.ModelProviderId, ct);
        if (provider is null)
        {
            return;
        }

        using var chatClient = chatClientFactory.Create(provider.Protocol, provider.BaseUrl, provider.ApiKey, evt.ModelName);
        var existing = await entryStore.GetActiveAsync(evt.UserId, ct);
        var changes = await extractor.ExtractAsync(existing, transcript, chatClient, ct);
        await entryStore.ApplyAsync(evt.UserId, evt.ConversationId, changes, ct);
    }
}
