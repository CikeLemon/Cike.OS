namespace Cike.OS.Runtime;

/// <summary>窗口里的一轮历史：轮次序号 + 该轮消息还原成的聊天消息（已按产生顺序）。</summary>
public sealed record HistoryTurn(long Sequence, IReadOnlyList<ChatMessage> Messages);

/// <summary>
/// 一轮运行的输入（Application 组装、运行时消费）：Agent、模型、用户消息、窗口历史、摘要、附件。
/// 运行时不落库；落库由 Application 在事件流结束后完成。
/// </summary>
public sealed record TurnRequest(
    long TenantId,
    long ConversationId,
    string? UserId,
    AgentEntity Agent,
    ModelProvider Provider,
    string ModelName,
    ReasoningEffort? ReasoningEffort,
    ChatMessage UserMessage,
    IReadOnlyList<HistoryTurn> History,
    string? Summary,
    long? SummaryUpToSequence,
    IReadOnlyList<ConversationFile> Files);

/// <summary>一次运行返回给端点的东西：事件流 + 结束后需要落库的状态。</summary>
public sealed class AgentRun
{
    /// <summary>由 Application 在建好轮次后回填。</summary>
    public long TurnId { get; set; }

    public required IAsyncEnumerable<TurnRunEvent> Events { get; init; }

    public RunState State { get; init; } = new();
}

/// <summary>运行过程中收集的状态，事件流走完后由 Application 落库。</summary>
public sealed class RunState
{
    /// <summary>框架在运行结束时交给历史提供者的完整响应消息。</summary>
    public IList<ChatMessage> ResponseMessages { get; set; } = [];

    /// <summary>工具调用耗时（毫秒），按 CallId。</summary>
    public Dictionary<string, int> ToolDurations { get; } = [];

    /// <summary>本轮触发压缩时产生的新摘要与覆盖点；没有则为空。</summary>
    public SummaryUpdate? Summary { get; set; }
}

public sealed record SummaryUpdate(string Summary, long UpToSequence);

/// <summary>SSE 事件的无传输形态。</summary>
public abstract record TurnRunEvent
{
    public sealed record Notice(string Message) : TurnRunEvent;

    public sealed record Text(string Delta) : TurnRunEvent;

    public sealed record Reasoning(string Delta) : TurnRunEvent;

    public sealed record ToolCall(string CallId, string Name, string Arguments) : TurnRunEvent;

    public sealed record ToolResult(string CallId, int DurationMs) : TurnRunEvent;

    public sealed record Done : TurnRunEvent;

    public sealed record Error(string Message) : TurnRunEvent;
}

/// <summary>模型客户端的构造请求：提供方（连接）+ 模型名 + 选项覆盖。</summary>
public sealed record ChatClientRequest(ModelProvider Provider, string ModelName, AgentOptions Options, ReasoningEffort? ReasoningEffort);
