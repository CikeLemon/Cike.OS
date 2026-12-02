using Cike.OS.Caching;
using System.Collections.Concurrent;

namespace Cike.OS.Runtime.Tools;

public class ToolService(IToolCacheService toolCacheService, IMcpConnectionFactory mcpConnectionFactory) : IScopedDependency, ISingletonDependency
{
    private readonly ConcurrentDictionary<long, (McpConnection McpConnection, DateTime InitTime)> _mcpConnectionDic = new ConcurrentDictionary<long, (McpConnection McpConnection, DateTime InitTime)>();

    private readonly ConcurrentDictionary<long, (AIFunction Tool, DateTime InitTime)> _functionsDic = new ConcurrentDictionary<long, (AIFunction Tool, DateTime InitTime)>();

    public async Task GetToolsAsync(List<(AgentToolType Type, long ToolId)> agentTools, Dictionary<long, Dictionary<string, string>> toolParameters, CancellationToken cancellationToken = default)
    {
        var toolPackageIds = agentTools.Where(e => e.Type == AgentToolType.ToolPackage).Select(e => e.ToolId).ToList();
        var toolIds = agentTools.Where(e => e.Type == AgentToolType.Tool).Select(e => e.ToolId).ToList();

        var toolPackageTools = await toolCacheService.GetByToolPackageIdsAsync(toolPackageIds, cancellationToken);
        var tools = await toolCacheService.GetListAsync(toolIds, cancellationToken);
        tools = tools.Concat(toolPackageTools).DistinctBy(e => e.Id);
        foreach (var item in tools)
        {
            switch (item.Type)
            {
                case ToolType.Skill:
                    break;
                case ToolType.HttpMcp:
                case ToolType.StdioMcp:
                    if (!_mcpConnectionDic.TryGetValue(item.Id, out var value) || value.InitTime < item.UpdatedAt)
                    {
                        var mcpConnection = await mcpConnectionFactory.CreateAsync(item.Setting, toolParameters.GetOrDefault(item.Id), cancellationToken);
                        _mcpConnectionDic.TryAdd(item.Id, (mcpConnection, item.UpdatedAt));
                    }
                    break;
                default:
                    break;
            }
        }
    }
}
