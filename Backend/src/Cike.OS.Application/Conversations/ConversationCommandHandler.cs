using Cike.Data.Domain.Repositories;
using Cike.EventBus.Local;
using Cike.MultiTenancy;
using Cike.OS.Application.Conversations.Commands;
using Cike.OS.Application.Contracts.Conversations.Dtos;
using Cike.OS.Runtime;
using Cike.Security;
using Microsoft.Extensions.Options;

namespace Cike.OS.Application.Conversations;

/// <summary>
/// 会话用例。发送 / 创建 / 重新生成三条只负责建轮次、落用户消息、组装运行请求并把事件流挂回 Command，
/// 由端点枚举事件流写 SSE；流结束后端点再发布 <see cref="FinishConversationTurnCommand"/> 落库响应消息与状态
/// （框架事务在 Handler 返回后提交，流式期间不能依赖请求的 UoW）。
/// </summary>
public class ConversationCommandHandler(
    IRepository<Conversation, long> conversationRepository,
    IRepository<ConversationMessage, long> messageRepository,
    IRepository<ConversationMessageEvent, long> eventRepository,
    IRepository<ConversationFile, long> fileRepository,
    IReadOnlyRepository<ConversationFile, long> fileReadRepository,
    IReadOnlyRepository<AgentEntity, long> agentRepository,
    IReadOnlyRepository<ModelProvider, long> providerRepository,
    ICurrentUser currentUser,
    IAgentRunner agentRunner,
    UserContentBuilder userContentBuilder,
    IVectorIndexer vectorIndexer,
    IConversationFileStorage fileStorage,
    ToolWarmer toolWarmer,
    IOptions<ConversationRuntimeOptions> options)
{
    public const int TitleLength = 30;
    public const string DeletedAgentName = "Agent 已删除";

    private string RequireUserId() => currentUser.Id
        ?? throw new UserFriendlyException("Current user id is required.");

    [LocalEventHandler]
    public async Task CreateAsync(CreateConversationCommand command, CancellationToken cancellationToken = default)
    {
        var dto = command.Dto;
        var (agent, provider) = await ValidateAsync(dto, dto.AgentId, cancellationToken);
        var files = await LoadOwnedFilesAsync(dto.FileIds, cancellationToken);

        var conversation = Conversation.Create(dto.AgentId, TitleOf(dto.Text, files));
        await conversationRepository.InsertAsync(conversation, cancellationToken: cancellationToken);

        var turn = ConversationMessage.Create(conversation.Id, 1, provider.Id, dto.ModelName, dto.ReasoningEffort);
        turn.AppendEvent(ConversationMessageEvent.Create(ChatRole.User, await userContentBuilder.BuildAsync(dto.Text, files, cancellationToken)));
        await messageRepository.InsertAsync(turn, cancellationToken: cancellationToken);

        await AttachFilesAsync(files, conversation.Id, cancellationToken);
        command.ConversationId = conversation.Id;
        command.Title = conversation.Title;
        command.TurnId = turn.Id;
        command.Run = await CreateRunAsync(conversation, agent, provider, dto, turn.Events[0], [], files, cancellationToken);
        command.Run.TurnId = turn.Id;
    }

    [LocalEventHandler]
    public async Task SendMessageAsync(SendMessageCommand command, CancellationToken cancellationToken = default)
    {
        var dto = command.Dto;
        var conversation = await FindConversationAsync(command.ConversationId, cancellationToken);
        var (agent, provider) = await ValidateAsync(dto, conversation.AgentId, cancellationToken);
        var files = await LoadOwnedFilesAsync(dto.FileIds, cancellationToken);

        var sequence = await NextSequenceAsync(conversation.Id, cancellationToken);
        var turn = ConversationMessage.Create(conversation.Id, sequence, provider.Id, dto.ModelName, dto.ReasoningEffort);
        turn.AppendEvent(ConversationMessageEvent.Create(ChatRole.User, await userContentBuilder.BuildAsync(dto.Text, files, cancellationToken)));
        await messageRepository.InsertAsync(turn, cancellationToken: cancellationToken);

        await AttachFilesAsync(files, conversation.Id, cancellationToken);
        var window = await LoadWindowAsync(conversation, null, cancellationToken);
        var windowFiles = await LoadWindowFilesAsync(conversation, window, files, cancellationToken);
        command.TurnId = turn.Id;
        command.Run = await CreateRunAsync(conversation, agent, provider, dto, turn.Events[0], window, windowFiles, cancellationToken);
        command.Run.TurnId = turn.Id;
    }

    [LocalEventHandler]
    public async Task RegenerateAsync(RegenerateConversationMessageCommand command, CancellationToken cancellationToken = default)
    {
        var conversation = await FindConversationAsync(command.ConversationId, cancellationToken);
        var turn = await FindTurnAsync(command.MessageId, cancellationToken)
            ?? throw new UserFriendlyException("轮次不存在。");
        if (turn.ConversationId != conversation.Id)
        {
            throw new UserFriendlyException("轮次不存在。");
        }

        if (turn.Status == ConversationMessageStatus.InProgress)
        {
            throw new UserFriendlyException("轮次仍在生成中，不能重新生成。");
        }

        if (await NextSequenceAsync(conversation.Id, cancellationToken) - 1 != turn.Sequence)
        {
            throw new UserFriendlyException("只能对最后一个轮次重新生成。");
        }

        var removedEventIds = turn.Events.Skip(1).Select(x => x.Id).ToList();
        turn.ResetForRegenerate();
        await messageRepository.UpdateAsync(turn, cancellationToken: cancellationToken);
        await vectorIndexer.DeleteEventsAsync(removedEventIds, cancellationToken);

        var agent = await FindAgentAsync(conversation.AgentId, cancellationToken)
            ?? throw new UserFriendlyException("Agent 已删除，不能再对话。");
        var provider = await FindProviderAsync(turn.ModelProviderId, cancellationToken)
            ?? throw new UserFriendlyException("模型提供方不存在，请重新选择模型。");
        if (provider.Models.All(x => x.Name != turn.ModelName))
        {
            throw new UserFriendlyException("模型提供方下不存在该模型，请重新选择模型。");
        }

        var userEvent = turn.Events[0];
        var dto = new SendConversationMessageDto
        {
            ModelProviderId = turn.ModelProviderId,
            ModelName = turn.ModelName,
            ReasoningEffort = turn.ReasoningEffort,
        };
        var window = await LoadWindowAsync(conversation, turn.Sequence, cancellationToken);
        var windowFiles = await LoadWindowFilesAsync(conversation, window, [], cancellationToken);
        command.TurnId = turn.Id;
        command.Run = await CreateRunAsync(conversation, agent, provider, dto, userEvent, window, windowFiles, cancellationToken);
        command.Run.TurnId = turn.Id;
    }

    [LocalEventHandler]
    public async Task FinishAsync(FinishConversationTurnCommand command, CancellationToken cancellationToken = default)
    {
        var turn = await FindTurnAsync(command.TurnId, cancellationToken);
        if (turn == null)
        {
            return;
        }

        foreach (var message in CompleteDanglingToolCalls(command.Responses))
        {
            var callId = message.Contents.OfType<FunctionResultContent>().FirstOrDefault()?.CallId;
            int? duration = callId != null && command.ToolDurations.TryGetValue(callId, out var milliseconds) ? milliseconds : null;
            turn.AppendEvent(ConversationMessageEvent.Create(message.Role, message.Contents.ToList(), message.MessageId, duration));
        }

        switch (command.Status)
        {
            case ConversationMessageStatus.Completed:
                turn.Complete();
                break;
            case ConversationMessageStatus.Failed:
                turn.Fail(command.ErrorMessage ?? "模型调用失败。");
                break;
            default:
                turn.Cancel();
                break;
        }

        await messageRepository.UpdateAsync(turn, cancellationToken: cancellationToken);

        if (command.Summary != null)
        {
            var conversation = await FindConversationAsync(turn.ConversationId, cancellationToken);
            conversation.AdvanceSummary(command.Summary.Summary, command.Summary.UpToSequence);
            await conversationRepository.UpdateAsync(conversation, cancellationToken: cancellationToken);
        }
    }

    [LocalEventHandler]
    public async Task UpdateAsync(UpdateConversationCommand command, CancellationToken cancellationToken = default)
    {
        var conversation = await FindConversationAsync(command.Id, cancellationToken);
        conversation.Rename(command.Dto.Title);
        await conversationRepository.UpdateAsync(conversation, cancellationToken: cancellationToken);
    }

    [LocalEventHandler]
    public async Task DeleteAsync(DeleteConversationCommand command, CancellationToken cancellationToken = default)
    {
        var conversation = await FindConversationAsync(command.Id, cancellationToken);
        await conversationRepository.DeleteAsync(conversation, cancellationToken: cancellationToken);

        // 轮次与消息是独立聚合，按会话批量软删；向量与磁盘文件尽力而为
        var turnIds = await messageRepository.GetListAsync(x => x.ConversationId == conversation.Id, cancellationToken: cancellationToken);
        await eventRepository.DeleteManyAsync(
            await eventRepository.GetListAsync(x => turnIds.Select(t => t.Id).Contains(x.ConversationMessageId), cancellationToken: cancellationToken),
            cancellationToken: cancellationToken);
        await messageRepository.DeleteManyAsync(turnIds, cancellationToken: cancellationToken);

        await vectorIndexer.DeleteConversationAsync(conversation.TenantId, conversation.Id, cancellationToken);

        var files = await fileRepository.GetListAsync(x => x.ConversationId == conversation.Id, cancellationToken: cancellationToken);
        if (files.Count > 0)
        {
            await fileRepository.DeleteManyAsync(files, cancellationToken: cancellationToken);
        }

        // 磁盘文件尽力而为、并行删，不阻塞请求
        await Task.WhenAll(files.Select(file => Task.Run(() => fileStorage.Delete(file.StoragePath), cancellationToken)));
    }

    /// <summary>
    /// 轮次中途失败 / 被停止时，工具调用可能没有等到结果：没有配对结果的调用会被模型端拒绝，下一轮窗口带上它就会整条会话报错。
    /// 这里给每个悬空调用补一条占位结果。
    /// </summary>
    private static IEnumerable<ChatMessage> CompleteDanglingToolCalls(IList<ChatMessage> responses)
    {
        var callIds = responses.SelectMany(x => x.Contents).OfType<FunctionCallContent>().Select(x => x.CallId).ToHashSet();
        var resultIds = responses.SelectMany(x => x.Contents).OfType<FunctionResultContent>().Select(x => x.CallId).ToHashSet();
        foreach (var message in responses)
        {
            yield return message;
        }

        var dangling = callIds.Except(resultIds).ToList();
        if (dangling.Count > 0)
        {
            yield return new ChatMessage(ChatRole.Tool, dangling.Select(id => (AIContent)new FunctionResultContent(id, "（本轮已中断，工具未返回结果）")).ToList());
        }
    }

    /// <summary>打开会话（拉历史）时后台预热该 Agent 的 MCP 连接，首条消息不等握手。</summary>
    public void WarmTools(Conversation conversation)
    {
        toolWarmer.WarmInBackground(conversation.TenantId, conversation.AgentId);
    }

    private async Task<AgentRun> CreateRunAsync(
        Conversation conversation,
        AgentEntity agent,
        ModelProvider provider,
        SendConversationMessageDto dto,
        ConversationMessageEvent userEvent,
        IReadOnlyList<HistoryTurn> window,
        IReadOnlyList<ConversationFile> files,
        CancellationToken cancellationToken)
    {
        var userMessage = new ChatMessage(userEvent.Role, userEvent.Contents) { MessageId = userEvent.MessageId };
        var request = new TurnRequest(
            conversation.TenantId,
            conversation.Id,
            currentUser.Id,
            agent,
            provider,
            dto.ModelName,
            dto.ReasoningEffort,
            userMessage,
            window,
            conversation.Summary,
            conversation.SummaryUpToSequence,
            files);
        return await agentRunner.CreateRunAsync(request, cancellationToken);
    }

    /// <summary>创建 / 发送共用的数据校验：Agent 存在且未删除、提供方下模型存在；文件归属在加载时一并校验。</summary>
    private async Task<(AgentEntity Agent, ModelProvider Provider)> ValidateAsync(SendConversationMessageDto dto, long agentId, CancellationToken cancellationToken)
    {
        var agent = await FindAgentAsync(agentId, cancellationToken)
            ?? throw new UserFriendlyException("Agent 已删除，不能再对话。");
        var provider = await FindProviderAsync(dto.ModelProviderId, cancellationToken)
            ?? throw new UserFriendlyException("模型提供方不存在，请重新选择。");
        if (provider.Models.All(x => x.Name != dto.ModelName))
        {
            throw new UserFriendlyException("模型提供方下不存在该模型，请重新选择。");
        }

        return (agent, provider);
    }

    private async Task<AgentEntity?> FindAgentAsync(long id, CancellationToken cancellationToken)
    {
        using var _ = agentRepository.BeginAsNoTracking();
        var agents = await agentRepository.ToListAsync(agentRepository.WithDetails(x => x.Tools, x => x.ToolConfigurations).Where(x => x.Id == id), cancellationToken);
        return agents.FirstOrDefault();
    }

    private async Task<ModelProvider?> FindProviderAsync(long id, CancellationToken cancellationToken)
    {
        using var _ = providerRepository.BeginAsNoTracking();
        var providers = await providerRepository.ToListAsync(providerRepository.WithDetails(x => x.Models).Where(x => x.Id == id), cancellationToken);
        return providers.FirstOrDefault();
    }

    private async Task<Conversation> FindConversationAsync(long id, CancellationToken cancellationToken)
    {
        var conversations = await conversationRepository.GetListAsync(x => x.Id == id, cancellationToken: cancellationToken);
        return conversations.FirstOrDefault() ?? throw new UserFriendlyException("会话不存在。");
    }

    private async Task<ConversationMessage?> FindTurnAsync(long id, CancellationToken cancellationToken)
    {
        var turns = await messageRepository.ToListAsync(messageRepository.WithDetails(x => x.Events).Where(x => x.Id == id), cancellationToken);
        return turns.FirstOrDefault();
    }

    private async Task<IReadOnlyList<ConversationFile>> LoadOwnedFilesAsync(List<long>? fileIds, CancellationToken cancellationToken)
    {
        if (fileIds is not { Count: > 0 })
        {
            return [];
        }

        var userId = RequireUserId();
        var files = await fileRepository.GetListAsync(x => fileIds.Contains(x.Id), cancellationToken: cancellationToken);
        if (files.Count != fileIds.Count || files.Any(x => x.UploaderId != userId))
        {
            throw new UserFriendlyException("部分文件不存在或不属于当前用户。");
        }

        return files.OrderBy(x => fileIds.IndexOf(x.Id)).ToList();
    }

    private async Task AttachFilesAsync(IReadOnlyList<ConversationFile> files, long conversationId, CancellationToken cancellationToken)
    {
        if (files.Count == 0)
        {
            return;
        }

        foreach (var file in files)
        {
            file.AttachTo(conversationId);
        }

        await fileRepository.UpdateManyAsync(files.ToList(), cancellationToken: cancellationToken);
    }

    private async Task<long> NextSequenceAsync(long conversationId, CancellationToken cancellationToken)
    {
        using var _ = messageRepository.BeginAsNoTracking();
        var sequences = await messageRepository.ToListAsync(
            messageRepository.GetQueryable().Where(x => x.ConversationId == conversationId).Select(x => (long?)x.Sequence),
            cancellationToken);
        return (sequences.Max() ?? 0) + 1;
    }

    /// <summary>
    /// 窗口原文：摘要覆盖点之后、序号小于 beforeSequence（重新生成时排除本轮）的最近 N 轮，按序号升序还原成聊天消息；
    /// 窗口第一条若是工具结果则向前多取一轮补齐配对。进行中的轮次不进窗口。
    /// </summary>
    private async Task<IReadOnlyList<HistoryTurn>> LoadWindowAsync(Conversation conversation, long? beforeSequence, CancellationToken cancellationToken)
    {
        using var _ = messageRepository.BeginAsNoTracking();
        var query = messageRepository.WithDetails(x => x.Events)
            .Where(x => x.ConversationId == conversation.Id
                        && x.Status != ConversationMessageStatus.InProgress
                        && (conversation.SummaryUpToSequence == null || x.Sequence > conversation.SummaryUpToSequence)
                        && (beforeSequence == null || x.Sequence < beforeSequence));
        var turns = await messageRepository.ToListAsync(query.OrderByDescending(x => x.Sequence).Take(options.Value.WindowMessages), cancellationToken);

        if (turns.Count > 0 && turns[0].Events.Count > 0 && turns[0].Events[0].Contents.OfType<FunctionResultContent>().Any())
        {
            var earliest = turns[0].Sequence;
            var extra = await messageRepository.ToListAsync(
                messageRepository.WithDetails(x => x.Events).Where(x => x.ConversationId == conversation.Id && x.Sequence < earliest).OrderByDescending(x => x.Sequence).Take(1),
                cancellationToken);
            turns.InsertRange(0, extra);
        }

        turns.Reverse();
        return turns.Select(x => new HistoryTurn(x.Sequence, x.Events.Select(ToChatMessage).ToList())).ToList();
    }

    /// <summary>窗口与本轮里引用到的全部文件（水合图片字节用）：本轮文件优先，窗口里其他文件批量取回。</summary>
    private async Task<IReadOnlyList<ConversationFile>> LoadWindowFilesAsync(Conversation conversation, IReadOnlyList<HistoryTurn> window, IReadOnlyList<ConversationFile> current, CancellationToken cancellationToken)
    {
        var referenced = new HashSet<long>();
        foreach (var content in window.SelectMany(x => x.Messages).SelectMany(x => x.Contents))
        {
            if (ContentHydrator.TryGetFileId(content, out var fileId))
            {
                referenced.Add(fileId);
            }
        }

        referenced.ExceptWith(current.Select(x => x.Id));
        if (referenced.Count == 0)
        {
            return current;
        }

        var ids = referenced.ToList();
        // 窗口里的引用只可能来自本会话的历史消息：按会话归属取回，不把其他会话 / 用户的文件字节发给模型
        var others = await fileReadRepository.GetListAsync(x => x.ConversationId == conversation.Id && ids.Contains(x.Id), cancellationToken: cancellationToken);
        return [.. current, .. others];
    }

    private static ChatMessage ToChatMessage(ConversationMessageEvent @event) =>
        new(@event.Role, @event.Contents) { MessageId = @event.MessageId };

    /// <summary>标题取首条消息前 30 字；只有文件时取第一个文件名。</summary>
    private static string TitleOf(string? text, IReadOnlyList<ConversationFile> files)
    {
        var source = !string.IsNullOrWhiteSpace(text) ? text.Trim() : files.FirstOrDefault()?.Name ?? "新对话";
        if (source.Length <= TitleLength)
        {
            return source;
        }

        // 不把代理对（emoji 等）截成半个
        var cut = char.IsHighSurrogate(source[TitleLength - 1]) ? TitleLength - 1 : TitleLength;
        return source[..cut];
    }
}
