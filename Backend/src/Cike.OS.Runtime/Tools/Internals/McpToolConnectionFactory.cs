namespace Cike.OS.Runtime.Tools.Internals;

public sealed class McpToolConnectionFactory : IMcpConnectionFactory, ISingletonDependency
{
    public async Task<McpConnection> CreateAsync(ToolSetting toolSetting, IReadOnlyDictionary<string, string>? values, CancellationToken cancellationToken = default)
    {
        IClientTransport transport;
        switch (toolSetting)
        {
            case HttpMcpToolSetting http:
                {
                    var headers = (http.AdditionalHeaders ?? new Dictionary<string, ToolValue>())
                        .ToDictionary(x => x.Key, x => x.Value.Type == ToolValueType.Literal ? x.Value.Value : values?.GetValueOrDefault(x.Value.Value, string.Empty) ?? "");
                    transport = new HttpClientTransport(new HttpClientTransportOptions
                    {
                        Endpoint = new Uri(http.Endpoint),
                        AdditionalHeaders = headers,
                        TransportMode = http.TransportMode,
                        ConnectionTimeout = http.ConnectionTimeout,
                        MaxReconnectionAttempts = http.MaxReconnectionAttempts,
                        DefaultReconnectionInterval = http.DefaultReconnectionInterval,
                    });
                    break;
                }

            case StdioMcpToolSetting stdio:
                {
                    var environment = (stdio.EnvironmentVariables ?? new Dictionary<string, ToolValue>())
                        .ToDictionary(x => x.Key, x => (string?)(x.Value.Type == ToolValueType.Literal ? x.Value.Value : values?.GetValueOrDefault(x.Value.Value, string.Empty)));
                    transport = new StdioClientTransport(new StdioClientTransportOptions
                    {
                        Command = stdio.Command,
                        Arguments = stdio.Arguments?.ToList(),
                        WorkingDirectory = stdio.WorkingDirectory,
                        EnvironmentVariables = environment,
                    });
                    break;
                }

            default:
                throw new UserFriendlyException($"工具 toolSetting 不是 MCP 形态，无法建立连接。");
        }

        var client = await McpClient.CreateAsync(transport, new McpClientOptions(), cancellationToken: cancellationToken);
        try
        {
            var tools = await client.ListToolsAsync(cancellationToken: cancellationToken);
            return new McpConnection(client, tools.Cast<AIFunction>().ToList());
        }
        catch
        {
            await client.DisposeAsync();
            throw;
        }
    }
}
