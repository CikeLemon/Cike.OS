using System.Runtime.CompilerServices;
using Cike.OS.Domain.Entities;
using Cike.OS.Runtime;
using Microsoft.Extensions.AI;

namespace Cike.OS.Tests.Infrastructure;

/// <summary>
/// AI 侧最高接缝：按脚本回复的假 IChatClient。非流式请求直接按脚本回复；流式请求把脚本回复的文本按 2 字一帧推出去，
/// 思考 / 工具调用等复杂脚本由各用例自行注入 Handler。测试用假实现替换 ProtocolChatClientFactory。
/// </summary>
public sealed class ScriptedChatClient(Func<IReadOnlyList<ChatMessage>, Task<ChatResponse>> handler) : IChatClient
{
    public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        => handler(messages.ToList());

    public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var response = await handler(messages.ToList());
        foreach (var message in response.Messages)
        {
            foreach (var content in message.Contents)
            {
                switch (content)
                {
                    case TextContent text:
                        for (var offset = 0; offset < text.Text.Length; offset += 2)
                        {
                            yield return new ChatResponseUpdate(ChatRole.Assistant, text.Text.Substring(offset, Math.Min(2, text.Text.Length - offset)));
                        }

                        break;
                    case TextReasoningContent reasoning:
                        yield return new ChatResponseUpdate(ChatRole.Assistant, [reasoning]);
                        break;
                    case FunctionCallContent call:
                        yield return new ChatResponseUpdate(ChatRole.Assistant, [call]);
                        break;
                }
            }
        }
    }

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose()
    {
    }
}

/// <summary>可按用例改脚本的假客户端工厂：默认回声「回复：{用户文本}」。</summary>
public sealed class FakeChatClientFactory : IChatClientFactory
{
    public Func<IReadOnlyList<ChatMessage>, Task<ChatResponse>> Handler { get; set; } = messages =>
    {
        var userText = string.Concat(messages.Where(x => x.Role == ChatRole.User).SelectMany(x => x.Contents).OfType<TextContent>().Select(x => x.Text));
        return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, $"回复：{userText}")));
    };

    public IChatClient Create(ChatClientRequest request) => new ScriptedChatClient(Handler);

    public void Reset() => Handler = messages =>
    {
        var userText = string.Concat(messages.Where(x => x.Role == ChatRole.User).SelectMany(x => x.Contents).OfType<TextContent>().Select(x => x.Text));
        return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, $"回复：{userText}")));
    };
}

/// <summary>确定性假向量：按文本哈希生成 8 维向量，同一文本同一向量。</summary>
public sealed class FakeEmbeddingGenerator : IEmbeddingGenerator<string, Embedding<float>>
{
    public const int Dimension = 8;

    public Task<GeneratedEmbeddings<Embedding<float>>> GenerateAsync(IEnumerable<string> values, EmbeddingGenerationOptions? options = null, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(new GeneratedEmbeddings<Embedding<float>>(values.Select(value =>
        {
            var vector = new float[Dimension];
            foreach (var c in value)
            {
                vector[c % Dimension] += 1;
            }

            var norm = MathF.Sqrt(vector.Sum(x => x * x));
            for (var i = 0; i < Dimension; i++)
            {
                vector[i] = norm == 0 ? 0 : vector[i] / norm;
            }

            return new Embedding<float>(vector);
        })));
    }

    public object? GetService(Type serviceType, object? serviceKey = null) => null;

    public void Dispose()
    {
    }
}

public sealed class FakeEmbeddingGeneratorFactory : IEmbeddingGeneratorFactory
{
    public bool Enabled { get; set; } = true;

    public IEmbeddingGenerator<string, Embedding<float>>? Create() => Enabled ? new FakeEmbeddingGenerator() : null;
}

/// <summary>假 MCP 连接工厂：返回一个固定的函数，并记录每次建连的 (工具 Id, 参数值) 供断言键规则。</summary>
public sealed class FakeMcpConnectionFactory : IMcpConnectionFactory
{
    public List<(long ToolId, IReadOnlyDictionary<string, string> Values)> Calls { get; } = [];

    public bool Fail { get; set; }

    public Task<McpConnection> CreateAsync(Tool tool, IReadOnlyDictionary<string, string> values, CancellationToken cancellationToken = default)
    {
        if (Fail)
        {
            throw new InvalidOperationException("mcp unavailable");
        }

        Calls.Add((tool.Id, values));
        var function = AIFunctionFactory.Create(() => "ok", $"mcp_{tool.Id}", "fake mcp tool");
        return Task.FromResult(new McpConnection(null, [function]));
    }
}
