namespace Cike.OS.Runtime.Tools;

public interface IMcpConnectionFactory
{
    Task<McpConnection> CreateAsync(ToolSetting toolSetting, IReadOnlyDictionary<string, string>? values, CancellationToken cancellationToken = default);
}
