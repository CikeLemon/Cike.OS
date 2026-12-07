using System.Collections.Concurrent;
using Cike.OS.Domain.Entities;
using Cike.OS.Domain.Shared.Enums;
using Cike.OS.Domain.Shared.Json;
using Cike.OS.Memory;
using Cike.Core.DependencyInjection;
using Cike.Core.Exceptions;
using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Compaction;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Cike.OS.Runtime;

/// <summary>用户对一次等待确认的工具调用做出的决定。</summary>
public sealed record ToolCallDecision(string CallId, bool Approved);

public interface IConversationProcessor
{
    /// <summary>
    /// 处理一条助手消息：从模型取回复、调用工具、保存过程中产生的消息，直到结束或需要用户确认。
    /// 带上决定时表示对一次「等待确认」的工具调用做出决定：带着用户的答复从已保存的历史继续处理。
    /// </summary>
    Task ProcessAsync(long messageId, ToolCallDecision? decision = null, CancellationToken ct = default);

    /// <summary>用户点了停止。</summary>
    void Cancel(long messageId);
}

/// <summary>
/// 对话运行时的核心：一条助手消息的一次处理过程。标为 Scoped，在调用方的作用域里使用仓储；
/// 同一个会话同一时刻只处理一条消息。
/// 需要确认的工具走 MAF 的审批流：模型要调用时这次运行就结束，消息进入「等待确认」，
/// 用户决定后另起一次运行、带着答复从历史继续。等待期间不占用任何后台处理、连接或事务。
/// </summary>
public sealed class ConversationProcessor(
    IRepository<Conversation, long> conversations,
    IRepository<ConversationMessage, long> messages,
    IRepository<ConversationMessageEvent, long> events,
    IReadOnlyRepository<ModelProvider, long> modelProviders,
    IChatClientFactory chatClientFactory,
    IEnabledToolLoader toolLoader,
    IConversationToolFactory toolFactory,
    ConversationFileContentBuilder fileContentBuilder,
    IMemoryEntryStore memoryEntryStore,
    IMemoryRecall memoryRecall,
    IConversationEventNotifier notifier,
    IOptions<RuntimeOptions> options,
    ILogger<ConversationProcessor> logger) : IConversationProcessor, IScopedDependency
{
    /// <summary>同一个会话同一时刻只处理一条消息。最后一个使用者离开时从表里移除，不让它随会话数无限增长。</summary>
    private sealed class ConversationGate
    {
        public SemaphoreSlim Semaphore { get; } = new(1, 1);

        public int Users { get; set; }
    }

    private static readonly object GatesLock = new();
    private static readonly Dictionary<long, ConversationGate> Gates = new();
    private static readonly ConcurrentDictionary<long, CancellationTokenSource> Cancellations = new();

    public void Cancel(long messageId)
    {
        if (Cancellations.TryGetValue(messageId, out var cts))
        {
            cts.Cancel();
        }
    }

    public async Task ProcessAsync(long messageId, ToolCallDecision? decision = null, CancellationToken ct = default)
    {
        var conversationId = (await messages.FindAsync(messageId, ct))?.ConversationId
            ?? throw new UserFriendlyException("消息不存在。");
        var gate = EnterGate(conversationId);
        ConversationMessage? message = null;
        CancellationTokenSource? cts = null;

        // 开始处理之前出的错（例如这个决定对应的等待已经结束）不改消息状态：消息可能已经完成了
        var started = false;
        var entered = false;
        try
        {
            await gate.Semaphore.WaitAsync(ct);
            entered = true;

            // 拿到会话锁之后再读一次：等锁期间这条消息可能已经被另一次处理改过状态
            message = await messages.FindAsync(messageId, ct) ?? throw new UserFriendlyException("消息不存在。");
            var conversation = await conversations.GetAsync(message.ConversationId, ct);

            cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            Cancellations[messageId] = cts;

            var input = decision is null ? InputOf(message) : ApprovalResponseOf(message, decision);
            started = true;
            if (decision is not null)
            {
                message.Resume();
                await messages.UpdateAsync(message, cancellationToken: ct);
                PublishStatus(message, ConversationMessageStatus.InProgress);
            }

            await RunAsync(message, conversation, input, cts.Token);
        }
        catch (OperationCanceledException) when (cts is not null && cts.IsCancellationRequested && started)
        {
            message!.Cancel();
            await messages.UpdateAsync(message, cancellationToken: CancellationToken.None);
            PublishStatus(message, ConversationMessageStatus.Cancelled);
            notifier.Complete(message.Id);
        }
        catch (Exception ex) when (!started)
        {
            logger.LogWarning(ex, "没有处理助手消息 {MessageId}。", messageId);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "处理助手消息 {MessageId} 失败。", messageId);
            message!.Fail(ex.Message);
            await messages.UpdateAsync(message, cancellationToken: CancellationToken.None);
            PublishStatus(message, ConversationMessageStatus.Failed);
            notifier.Complete(message.Id);
        }
        finally
        {
            Cancellations.TryRemove(messageId, out _);
            cts?.Dispose();
            LeaveGate(conversationId, gate, entered);
        }
    }

    private static ConversationGate EnterGate(long conversationId)
    {
        lock (GatesLock)
        {
            if (!Gates.TryGetValue(conversationId, out var gate))
            {
                gate = new ConversationGate();
                Gates[conversationId] = gate;
            }

            gate.Users++;
            return gate;
        }
    }

    /// <param name="entered">是否真的排到了锁；排队途中被取消时为 false，这时不能释放。</param>
    private static void LeaveGate(long conversationId, ConversationGate gate, bool entered)
    {
        if (entered)
        {
            gate.Semaphore.Release();
        }

        lock (GatesLock)
        {
            // 还有人在排队（或刚排上）时保留，最后一个离开时移除
            if (--gate.Users == 0 && Gates.TryGetValue(conversationId, out var current) && current == gate)
            {
                Gates.Remove(conversationId);
            }
        }
    }

    private ConversationRunState? _state;

    private async Task RunAsync(ConversationMessage message, Conversation conversation, ChatMessage input, CancellationToken ct)
    {
        var provider = await modelProviders.GetAsync(message.ModelProviderId, ct);
        _state = NewState(message);
        using var chatClient = new FileContentChatClient(
            new TimingChatClient(chatClientFactory.Create(provider.Protocol, provider.BaseUrl, provider.ApiKey, message.ModelName), _state), fileContentBuilder);

        // 工具与记忆都按会话的创建人隔离
        var userId = conversation.CreatedBy.ToString();
        var tools = await toolLoader.LoadAsync(userId, ct);
        await using var toolSet = await toolFactory.CreateAsync(tools, _state.RecordToolCall, ct);

        var history = new ConversationChatHistoryProvider(events, messages, conversation, _state, StoredAsync);

        var query = input.Contents.OfType<TextContent>().Select(x => x.Text).FirstOrDefault(x => !string.IsNullOrWhiteSpace(x)) ?? string.Empty;
        var memory = new MemoryContextProvider(userId, query, memoryEntryStore, memoryRecall,
            options.Value.ResidentMemoryLimit, options.Value.RecallTopK, DateTime.Now, logger);

        var instructions = string.Join(Environment.NewLine + Environment.NewLine,
            new[] { options.Value.SystemPrompt, toolSet.Instructions }.Where(x => !string.IsNullOrWhiteSpace(x)));

        var agent = chatClient.AsAIAgent(new ChatClientAgentOptions
        {
            ChatOptions = new ChatOptions { Instructions = instructions, Tools = toolSet.Functions.Cast<AITool>().ToList() },
            ChatHistoryProvider = history,
            // 上下文接近模型上限时，用框架自带的压缩策略在这一次运行里丢掉最早的工具结果与旧消息
            AIContextProviders =
            [
                new CompactionProvider(new ContextWindowCompactionStrategy(options.Value.MaxContextWindowTokens, options.Value.MaxOutputTokens)),
                memory,
            ],

            // 工具循环里每调用一次模型就保存一次历史：模型的每次回复、每个工具结果按发生顺序成为事件
            RequirePerServiceCallChatHistoryPersistence = true,

            // 每次运行都从数据库重建历史，不跨请求保留框架的会话对象；框架自带的「按会话里登记的请求核对答复」没有东西可核对，会把用户的决定当成无效，
            // 所以关掉它。历史只由服务端从已保存的事件生成，调用方无法伪造确认请求。
            DisableApprovalResponseBinding = true,
        });

        var updates = new List<AgentResponseUpdate>();
        await foreach (var update in agent.RunStreamingAsync([input], cancellationToken: ct))
        {
            updates.Add(update);
            if (!string.IsNullOrEmpty(update.Text))
            {
                notifier.Publish(new ConversationNotification(message.Id, 0, ConversationNotificationType.Update, update.Text));
            }
        }

        // 模型要调用需要确认的工具：框架不执行它，把这次调用作为审批请求交回来。本次运行到此结束，等用户决定。
        if (updates.SelectMany(x => x.Contents).OfType<ToolApprovalRequestContent>().Any())
        {
            message.WaitForApproval();
            await messages.UpdateAsync(message, cancellationToken: ct);
            PublishStatus(message, ConversationMessageStatus.WaitingApproval);
            notifier.Complete(message.Id);
            return;
        }

        message.Complete();
        await messages.UpdateAsync(message, cancellationToken: ct);
        PublishStatus(message, ConversationMessageStatus.Completed);
        notifier.Complete(message.Id);

        // 摘要只是给以后的对话省上下文：失败或被取消都不能影响这条已经完成的回复
        try
        {
            await SummarizeAsync(conversation, chatClient, ct);
        }
        catch (OperationCanceledException)
        {
            // 下次对话时再生成摘要
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "为会话 {ConversationId} 生成摘要失败。", conversation.Id);
        }
    }

    /// <summary>
    /// 用户对等待确认的调用做出的决定，作为下一条输入交给模型：同意时框架执行这次调用，拒绝时把拒绝作为工具结果。
    /// 等待的那次调用取自已保存的事件，所以用户只能对模型确实发出过的调用做决定。
    /// </summary>
    private ChatMessage ApprovalResponseOf(ConversationMessage message, ToolCallDecision decision)
    {
        if (message.Status != ConversationMessageStatus.WaitingApproval)
        {
            throw new UserFriendlyException("这条回复没有在等待确认的工具调用。");
        }

        var call = events.GetQueryable()
            .Where(x => x.ConversationMessageId == message.Id)
            .ToList()
            .OrderBy(x => x.Sequence)
            .SelectMany(x => x.Contents.OfType<FunctionCallContent>())
            .FirstOrDefault(x => x.CallId == decision.CallId)
            ?? throw new UserFriendlyException("这次工具调用不存在或已经处理过了。");

        var request = new ToolApprovalRequestContent(call.CallId, call);
        return new ChatMessage(ChatRole.User,
            [decision.Approved ? request.CreateResponse(approved: true) : request.CreateResponse(approved: false, "用户拒绝了这次工具调用。不要再次尝试，直接告诉用户这次操作没有执行。")]);
    }

    private ConversationRunState NewState(ConversationMessage message)
    {
        var existing = events.GetQueryable().Where(x => x.ConversationMessageId == message.Id).ToList();
        return new ConversationRunState(message.Id, existing);
    }

    /// <summary>这次处理要交给模型的第一条输入：用户这一条消息已经作为第一个事件保存，直接取它。</summary>
    private ChatMessage InputOf(ConversationMessage message)
    {
        var first = events.GetQueryable()
            .Where(x => x.ConversationMessageId == message.Id)
            .OrderBy(x => x.Sequence)
            .First();
        return new ChatMessage(first.Role, first.Contents);
    }

    private Task StoredAsync(ConversationMessageEvent created)
    {
        notifier.Publish(new ConversationNotification(created.ConversationMessageId, 0, ConversationNotificationType.Event,
            System.Text.Json.JsonSerializer.Serialize(new ConversationEventDto(created.Sequence, created.Role.Value, created.Contents, created.Duration), JsonHelper.WebOptions)));
        return Task.CompletedTask;
    }

    private void PublishStatus(ConversationMessage message, ConversationMessageStatus status) =>
        notifier.Publish(new ConversationNotification(message.Id, 0, ConversationNotificationType.Status, status.ToString()));

    /// <summary>摘要之后的历史文字太长时，让模型把旧摘要和这些消息合成新的摘要。</summary>
    private async Task SummarizeAsync(Conversation conversation, IChatClient chatClient, CancellationToken ct)
    {
        var history = await new ConversationChatHistoryProvider(events, messages, conversation, new ConversationRunState(0, []), _ => Task.CompletedTask).LoadAsync(ct);
        var text = string.Join(Environment.NewLine, history.SelectMany(x => x.Contents).OfType<TextContent>().Select(x => x.Text));
        if (text.Length <= options.Value.SummaryTriggerChars)
        {
            return;
        }

        var response = await chatClient.GetResponseAsync(
            "请把下面这段对话压缩成一段简明的摘要，保留用户的目标、已经确定的事实和决定、还没完成的事情：" + Environment.NewLine + text, cancellationToken: ct);
        conversation.UpdateSummary(response.Text, messages.GetQueryable().Where(x => x.ConversationId == conversation.Id).Max(x => x.Id));
        await conversations.UpdateAsync(conversation, cancellationToken: ct);
    }
}

/// <summary>推给前端的一条已保存事件。</summary>
public sealed record ConversationEventDto(int Sequence, string Role, IList<AIContent> Contents, int? Duration);
