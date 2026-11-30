namespace Cike.OS.Runtime;

/// <summary>一轮运行的入口：按请求装配 Agent 与工具，返回可枚举的事件流。</summary>
public interface IAgentRunner
{
    Task<AgentRun> CreateRunAsync(TurnRequest request, CancellationToken cancellationToken = default);
}

/// <summary>按模型提供方协议构造 IChatClient（测试用假实现替换）。</summary>
public interface IChatClientFactory
{
    IChatClient Create(ChatClientRequest request);
}

/// <summary>向量生成器：为空表示未配置 embedding（检索与写入都降级为空）。</summary>
public interface IEmbeddingGeneratorFactory
{
    IEmbeddingGenerator<string, Embedding<float>>? Create();
}

/// <summary>MCP 连接工厂（测试用假实现替换）：按解析后的参数值建立连接并列出工具。</summary>
public interface IMcpConnectionFactory
{
    Task<McpConnection> CreateAsync(Tool tool, IReadOnlyDictionary<string, string> values, CancellationToken cancellationToken = default);
}

/// <summary>一次 MCP 连接及其工具列表；Client 可空（测试假实现没有真实客户端）。</summary>
public sealed record McpConnection(McpClient? Client, IList<AIFunction> Tools) : IAsyncDisposable
{
    public async ValueTask DisposeAsync()
    {
        if (Client != null)
        {
            await Client.DisposeAsync();
        }
    }
}
