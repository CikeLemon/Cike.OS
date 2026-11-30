using Microsoft.Agents.AI;
using Microsoft.Agents.AI.Compaction;
using Microsoft.Extensions.Options;
using System.Runtime.CompilerServices;
using System.Text.Json;

namespace Cike.OS.Runtime;

/// <summary>
/// 一轮运行的装配：模型客户端 → 工具 → 历史提供者（唯一窗口所有者）+ 轮内压缩安全网 → 每轮新建 ChatClientAgent 与 AgentSession，
/// 把框架的流式更新翻译成 <see cref="TurnRunEvent"/>；运行时不落库。
/// </summary>
public sealed class AgentRunner(
    IChatClientFactory chatClientFactory,
    ToolResolver toolResolver,
    ContentHydrator hydrator,
    ConversationSummarizer summarizer,
    ConversationArchivalSearch archivalSearch,
    IOptions<ConversationRuntimeOptions> options,
    ILogger<AgentRunner> logger) : IAgentRunner, ITransientDependency
{
    public async Task<AgentRun> CreateRunAsync(TurnRequest request, CancellationToken cancellationToken = default)
    {
        var chatClient = chatClientFactory.Create(new ChatClientRequest(request.Provider, request.ModelName, request.Agent.Options, request.ReasoningEffort));
        var files = request.Files.ToDictionary(x => x.Id);
        var history = await HydrateHistoryAsync(request, files, cancellationToken);
        request = request with { History = history, UserMessage = await hydrator.HydrateAsync(request.UserMessage, files, cancellationToken) };

        var state = new RunState();

        // 会话摘要：超过阈值就把最旧一半轮次连同旧摘要压成新摘要（只追加、不改原消息）
        if (summarizer.ShouldSummarize(history, request.Summary))
        {
            try
            {
                state.Summary = await summarizer.SummarizeAsync(chatClient, history, request.Summary, cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogWarning(exception, "Summarization failed and is skipped for this turn.");
            }
        }

        var effectiveHistory = state.Summary == null
            ? history
            : history.Where(x => x.Sequence > state.Summary.UpToSequence).ToList();
        var effectiveSummary = state.Summary?.Summary ?? request.Summary;
        request = request with { History = effectiveHistory, Summary = effectiveSummary };

        var archivalHits = await archivalSearch.SearchAsync(request, cancellationToken);
        var toolResolution = await toolResolver.ResolveAsync(request, cancellationToken);

        var provider = new ConversationChatHistoryProvider(request, archivalHits, state);
        // 轮内安全网（ADR 0009）：先折叠旧工具结果、再截断最旧的非 system 组；每轮新建会话，状态不跨轮
        var threshold = CompactionTriggers.TokensExceed(options.Value.CompactionThresholdTokens);
        var chatOptions = BuildChatOptions(request);
        // 指令与工具随 ChatOptions 携带，由 ChatClientAgent 负责调用循环
        chatOptions.Instructions = request.Agent.Instructions;
        chatOptions.Tools = toolResolution.Functions.Cast<AITool>().ToList();
        var agent = new ChatClientAgent(
            chatClient,
            new ChatClientAgentOptions
            {
                Name = request.Agent.Name,
                Description = request.Agent.Description,
                ChatOptions = chatOptions,
                ChatHistoryProvider = provider,
                AIContextProviders =
                [
                    new CompactionProvider(new PipelineCompactionStrategy(
                    [
                        new ToolResultCompactionStrategy(threshold, ToolResultCompactionStrategy.DefaultMinimumPreserved, null),
                        new TruncationCompactionStrategy(threshold, TruncationCompactionStrategy.DefaultMinimumPreserved, null),
                    ])),
                ],
            },
            null,
            null);

        return new AgentRun { State = state, Events = StreamAsync(agent, request, toolResolution, state, cancellationToken) };
    }

    private static async IAsyncEnumerable<TurnRunEvent> StreamAsync(
        ChatClientAgent agent,
        TurnRequest request,
        ToolResolver.Resolution tools,
        RunState state,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        foreach (var notice in tools.Notices)
        {
            yield return new TurnRunEvent.Notice(notice);
        }

        // 每轮新建会话（传 null 由框架创建），状态不跨轮，ADR 0009
        var callStarted = new Dictionary<string, long>();
        var collector = new ResponseCollector();
        await foreach (var update in agent.RunStreamingAsync(request.UserMessage, null, null, cancellationToken))
        {
            collector.Add(update);
            foreach (var content in update.Contents)
            {
                switch (content)
                {
                    case TextContent text when !string.IsNullOrEmpty(text.Text):
                        yield return new TurnRunEvent.Text(text.Text);
                        break;
                    case TextReasoningContent reasoning when !string.IsNullOrEmpty(reasoning.Text):
                        yield return new TurnRunEvent.Reasoning(reasoning.Text);
                        break;
                    case FunctionCallContent call:
                        callStarted[call.CallId] = Environment.TickCount64;
                        yield return new TurnRunEvent.ToolCall(call.CallId, call.Name, call.Arguments?.ToString() ?? string.Empty);
                        break;
                    case FunctionResultContent result:
                        var duration = callStarted.TryGetValue(result.CallId, out var started)
                            ? (int)Math.Min(int.MaxValue, Environment.TickCount64 - started)
                            : 0;
                        state.ToolDurations[result.CallId] = duration;
                        yield return new TurnRunEvent.ToolResult(result.CallId, duration);
                        break;
                }
            }
        }

        // 以流式更新归并出的消息为准（历史提供者在流式场景拿到的响应不含增量），没有时退回提供者的
        if (collector.Messages.Count > 0)
        {
            state.ResponseMessages = collector.Messages;
        }

        yield return new TurnRunEvent.Done();
    }

    /// <summary>把流式更新按角色归并成完整消息：文本 / 思考 / 工具调用归助手消息，工具结果归 tool 消息。</summary>
    private sealed class ResponseCollector
    {
        private readonly List<ChatMessage> _messages = [];

        public List<ChatMessage> Messages => _messages;

        public void Add(AgentResponseUpdate update)
        {
            foreach (var content in update.Contents)
            {
                if (content is TextContent { Text: var text } && string.IsNullOrEmpty(text))
                {
                    continue;
                }

                var role = content is FunctionResultContent ? ChatRole.Tool : update.Role ?? ChatRole.Assistant;
                var current = _messages.Count > 0 && _messages[^1].Role == role && update.MessageId == _messages[^1].MessageId ? _messages[^1] : null;
                if (current == null)
                {
                    current = new ChatMessage(role, []) { MessageId = update.MessageId };
                    _messages.Add(current);
                }

                current.Contents.Add(content);
            }
        }
    }

    private async Task<IReadOnlyList<HistoryTurn>> HydrateHistoryAsync(TurnRequest request, IReadOnlyDictionary<long, ConversationFile> files, CancellationToken cancellationToken)
    {
        var result = new List<HistoryTurn>(request.History.Count);
        foreach (var turn in request.History)
        {
            result.Add(turn with { Messages = await hydrator.HydrateAsync(turn.Messages, files, cancellationToken) });
        }

        return result;
    }

    private static ChatOptions BuildChatOptions(TurnRequest request)
    {
        var agent = request.Agent.Options;
        var chatOptions = new ChatOptions();
        if (agent.Temperature != null)
        {
            chatOptions.Temperature = agent.Temperature;
        }

        if (agent.MaxOutputTokens != null)
        {
            chatOptions.MaxOutputTokens = agent.MaxOutputTokens;
        }

        if (agent.TopP != null)
        {
            chatOptions.TopP = agent.TopP;
        }

        if (agent.FrequencyPenalty != null)
        {
            chatOptions.FrequencyPenalty = agent.FrequencyPenalty;
        }

        if (agent.PresencePenalty != null)
        {
            chatOptions.PresencePenalty = agent.PresencePenalty;
        }

        if (agent.StopSequences is { Count: > 0 })
        {
            chatOptions.StopSequences = agent.StopSequences;
        }

        if (agent.ToolMode != null)
        {
            chatOptions.ToolMode = agent.ToolMode;
        }

        if (agent.AllowMultipleToolCalls != null)
        {
            chatOptions.AllowMultipleToolCalls = agent.AllowMultipleToolCalls;
        }

        if (agent.ResponseFormat != null)
        {
            chatOptions.ResponseFormat = agent.ResponseFormat.Type == AgentChatResponseFormatType.Json
                ? new ChatResponseFormatJson(ParseSchema(agent.ResponseFormat.JsonSchemaDescriptor), agent.ResponseFormat.JsonSchemaName, null)
                : ChatResponseFormat.Text;
        }

        var effort = request.ReasoningEffort ?? agent.Reasoning?.Effort;
        if (effort != null || agent.Reasoning?.Output != null)
        {
            chatOptions.Reasoning = new ReasoningOptions
            {
                Effort = effort,
                Output = agent.Reasoning?.Output,
            };
        }

        return chatOptions;
    }

    private static JsonElement? ParseSchema(string? descriptor)
    {
        if (string.IsNullOrWhiteSpace(descriptor))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<JsonElement>(descriptor);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
