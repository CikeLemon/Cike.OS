using Cike.Data.Domain.Repositories;
using Cike.EventBus.Local;
using Cike.MultiTenancy;
using Cike.OS.Domain.Entities;
using Cike.OS.Domain.Shared.Enums;
using Cike.OS.Memory;
using Cike.OS.Runtime;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace Cike.OS.Application.Memories.Extraction;

/// <summary>
/// 后台消费 <see cref="ExtractMemoriesEvent"/>：取区间内的用户 / 助手消息 → 取该用户 × Agent 已有条目 →
/// LLM 提取 → 按增 / 改 / 删批量落库并同步向量索引。后台 Scope 没有租户上下文，先按事件里的 TenantId 显式切租户。
/// 无事务（后台事件语义），异常由框架记日志。
/// 模型客户端来自运行时的 <see cref="IChatClientFactory"/>；会话运行时重构落地前没有实现，此时记一条警告后跳过。
/// </summary>
public class ExtractMemoriesEventHandler(
    IRepository<MemoryEntry, long> memoryRepository,
    IReadOnlyRepository<ConversationMessage, long> messageRepository,
    IMemoryExtractor extractor,
    IMemoryVectorIndex vectorIndex,
    ICurrentTenant currentTenant,
    ILogger<ExtractMemoriesEventHandler> logger,
    IChatClientFactory? chatClientFactory = null)
{
    [LocalEventHandler]
    public Task HandleAsync(ExtractMemoriesEvent @event, CancellationToken cancellationToken = default) =>
        ExtractAsync(@event, cancellationToken);

    public async Task ExtractAsync(ExtractMemoriesEvent @event, CancellationToken cancellationToken = default)
    {
        using var _ = currentTenant.Change(@event.TenantId);

        if (chatClientFactory is null)
        {
            logger.LogWarning("没有注册 IChatClientFactory，记忆提取跳过（会话 {ConversationId}）。", @event.ConversationId);
            return;
        }

        var chatMessages = await LoadChatMessagesAsync(@event, cancellationToken);
        if (chatMessages.Count == 0)
        {
            return;
        }

        var existing = await memoryRepository.GetListAsync(
            x => x.AgentId == @event.AgentId && (x.UserId == @event.UserId || x.UserId == null),
            "Id asc",
            cancellationToken);
        var scope = new MemoryScope(@event.TenantId, @event.UserId, @event.AgentId, @event.ConversationId);

        var chatClient = await chatClientFactory.CreateAsync(@event.ModelProviderId, @event.ModelName, cancellationToken);
        var changes = await extractor.ExtractAsync(
            chatClient,
            scope,
            chatMessages,
            existing.Select(x => new MemorySnapshot(x.Id, x.Type, x.Content)).ToList(),
            cancellationToken);

        await ApplyAsync(changes, existing, scope, @event.ConversationId, cancellationToken);
    }

    /// <summary>区间内已完成轮次的用户 / 助手文本消息，按产生顺序；工具调用 / 结果不进提取。</summary>
    private async Task<List<ChatMessage>> LoadChatMessagesAsync(ExtractMemoriesEvent @event, CancellationToken cancellationToken)
    {
        using var _ = messageRepository.BeginAsNoTracking();

        var turns = await messageRepository.ToListAsync(
            messageRepository.WithDetails(x => x.Events)
                .Where(x => x.ConversationId == @event.ConversationId
                    && x.Sequence >= @event.FromSequence
                    && x.Sequence <= @event.ToSequence
                    && x.Status == ConversationMessageStatus.Completed)
                .OrderBy(x => x.Sequence),
            cancellationToken);

        return turns
            .SelectMany(turn => turn.Events.OrderBy(e => e.Sequence))
            .Where(e => e.Role == ChatRole.User || e.Role == ChatRole.Assistant)
            .Select(e => new ChatMessage(e.Role, string.Join("\n", e.Contents.OfType<TextContent>().Select(c => c.Text ?? string.Empty))))
            .Where(m => !string.IsNullOrWhiteSpace(m.Text))
            .ToList();
    }

    /// <summary>循环内只分类，循环外批量落库、一次 embedding 同步索引；改 / 删指向不存在条目的变更跳过。</summary>
    private async Task ApplyAsync(List<MemoryChange> changes, List<MemoryEntry> existing, MemoryScope scope, long conversationId, CancellationToken cancellationToken)
    {
        var existingById = existing.ToDictionary(x => x.Id);
        var adds = new List<MemoryEntry>();
        var updates = new List<MemoryEntry>();
        var deletes = new List<MemoryEntry>();

        foreach (var change in changes)
        {
            switch (change.Operation)
            {
                case MemoryChangeOperation.Add:
                    adds.Add(MemoryEntry.Create(scope.UserId, scope.AgentId, change.Type, change.Content, conversationId));
                    break;

                case MemoryChangeOperation.Update when existingById.TryGetValue(change.ExistingId!.Value, out var target):
                    target.Rewrite(change.Type, change.Content);
                    updates.Add(target);
                    break;

                case MemoryChangeOperation.Delete when existingById.TryGetValue(change.ExistingId!.Value, out var removed):
                    deletes.Add(removed);
                    break;

                default:
                    logger.LogWarning("记忆提取的变更 {Operation} 指向不存在的条目 {ExistingId}，已跳过。", change.Operation, change.ExistingId);
                    break;
            }
        }

        if (adds.Count > 0)
        {
            await memoryRepository.InsertManyAsync(adds, cancellationToken: cancellationToken);
        }

        if (updates.Count > 0)
        {
            await memoryRepository.UpdateManyAsync(updates, cancellationToken: cancellationToken);
        }

        if (deletes.Count > 0)
        {
            await memoryRepository.DeleteManyAsync(deletes, cancellationToken: cancellationToken);
            await vectorIndex.DeleteManyAsync(deletes.Select(x => x.Id).ToList(), cancellationToken);
        }

        // 索引作用域用条目自己的用户：共享条目（UserId 为空）被改写后仍是共享的
        await vectorIndex.UpsertManyAsync(
            adds.Concat(updates).Select(x => (x.Id, x.Content, new MemoryScope(x.TenantId, x.UserId, x.AgentId))).ToList(),
            cancellationToken);
    }
}
