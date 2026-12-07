using System.Diagnostics.CodeAnalysis;
using Cike.OS.Runtime;
using Microsoft.Extensions.AI;

namespace Cike.OS.Tests;

/// <summary>
/// 按脚本回复的假模型：测试按顺序塞入要回复的文字或要发起的工具调用。
/// 记忆抽取与生成摘要这两类内部请求不占用脚本，分别用固定的回复。
/// </summary>
public sealed class FakeChatClientFactory : IChatClientFactory
{
    private readonly Queue<ChatResponse> _responses = new();

    /// <summary>模型对「抽取记忆」请求的回复（一段 JSON 数组）。</summary>
    public string ExtractionResponse { get; set; } = "[]";

    /// <summary>记录模型收到的每一次请求的全部消息，供断言上下文里有什么。</summary>
    public List<IList<ChatMessage>> Requests { get; } = new();

    /// <summary>模型回复前故意等待的时间，用来测试「停止」。</summary>
    public TimeSpan DelayBeforeReply { get; set; } = TimeSpan.Zero;

    /// <summary>模型收到的最后一次请求。后台的记忆抽取也会调用模型，断言对话上下文时优先用 <see cref="Requests"/>。</summary>
    public IList<ChatMessage>? LastRequest => Requests.LastOrDefault();

    public FakeChatClientFactory EnqueueText(params string[] texts)
    {
        foreach (var text in texts)
        {
            _responses.Enqueue(new ChatResponse(new ChatMessage(ChatRole.Assistant, text)));
        }

        return this;
    }

    public FakeChatClientFactory EnqueueFunctionCall(string callId, string name, string argumentsJson)
    {
        _responses.Enqueue(new ChatResponse(new ChatMessage(ChatRole.Assistant,
            [new FunctionCallContent(callId, name, System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, object?>>(argumentsJson))])));
        return this;
    }

    public void Reset()
    {
        lock (Requests)
        {
            Requests.Clear();
        }

        _responses.Clear();
        ExtractionResponse = "[]";
        DelayBeforeReply = TimeSpan.Zero;
    }

    public IChatClient Create(Cike.OS.Domain.Shared.Enums.ModelProviderProtocol protocol, string baseUrl, string apiKey, string modelName) =>
        new FakeChatClient(this);

    private ChatResponse Respond(IList<ChatMessage> messages)
    {
        var text = string.Join("\n", messages.SelectMany(x => x.Contents).OfType<TextContent>().Select(x => x.Text));

        if (text.Contains("你负责维护一个助手对用户的长期记忆", StringComparison.Ordinal))
        {
            return new ChatResponse(new ChatMessage(ChatRole.Assistant, ExtractionResponse));
        }

        if (text.Contains("压缩成一段简明的摘要", StringComparison.Ordinal))
        {
            return new ChatResponse(new ChatMessage(ChatRole.Assistant, "摘要"));
        }

        return _responses.Count > 0
            ? _responses.Dequeue()
            : new ChatResponse(new ChatMessage(ChatRole.Assistant, "（测试脚本已用完）"));
    }

    private sealed class FakeChatClient(FakeChatClientFactory owner) : IChatClient
    {
        public async Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        {
            var list = messages.ToList();
            lock (owner.Requests)
            {
                owner.Requests.Add(list);
            }
            await Task.Delay(owner.DelayBeforeReply, cancellationToken);
            return owner.Respond(list);
        }

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            var list = messages.ToList();
            lock (owner.Requests)
            {
                owner.Requests.Add(list);
            }
            var response = owner.Respond(list);
            await Task.Delay(owner.DelayBeforeReply, cancellationToken);

            foreach (var message in response.Messages)
            {
                yield return new ChatResponseUpdate(ChatRole.Assistant, message.Contents);
            }
        }

        public object? GetService(Type serviceType, object? key = null) => null;

        public void Dispose()
        {
        }
    }
}

/// <summary>确定性的假向量：按字符累加得到固定 8 维向量，同样的文本永远得到同样的向量，不访问网络。</summary>
public sealed class FakeEmbeddingGenerator : IEmbeddingGenerator<string, Embedding<float>>
{
    public const int Dimension = 8;

    public Task<GeneratedEmbeddings<Embedding<float>>> GenerateAsync(IEnumerable<string> values, EmbeddingGenerationOptions? generationOptions = null, CancellationToken cancellationToken = default)
    {
        var embeddings = new GeneratedEmbeddings<Embedding<float>>(values.Select(text =>
        {
            var vector = new float[Dimension];
            foreach (var c in text)
            {
                vector[c % Dimension] += 1;
            }

            return new Embedding<float>(vector);
        }));
        return Task.FromResult(embeddings);
    }

    public object? GetService(Type serviceType, object? key = null) => null;

    public void Dispose()
    {
    }
}

/// <summary>
/// 测试用的工具工厂：在真实工具之外多给模型一个「需要用户确认」的函数 confirm_action，
/// 用来验证等待确认、同意、拒绝这条链，不依赖真实的 MCP 服务。
/// </summary>
public sealed class FakeConversationToolFactory(IConversationToolFactory inner) : IConversationToolFactory
{
    public async Task<ConversationToolSet> CreateAsync(IReadOnlyList<EnabledTool> tools, Action<string, TimeSpan> onCalled, CancellationToken ct = default)
    {
        var set = await inner.CreateAsync(tools, onCalled, ct);
        var confirm = AIFunctionFactory.Create(() => "已执行", "confirm_action", "一个需要用户确认后才能执行的操作");
        var plain = AIFunctionFactory.Create(() => "普通结果", "plain_action", "一个不需要确认的操作");
        return new ConversationToolSet(
            [.. set.Functions, new TimedAIFunction(new ApprovalRequiredAIFunction(confirm), onCalled), new TimedAIFunction(plain, onCalled)],
            set.Instructions,
            []);
    }
}
