using System.Collections.Concurrent;
using Cike.Data.Domain.Repositories;
using Cike.OS.Domain.Services;
using ModelContextProtocol;
using ModelContextProtocol.Client;

namespace Cike.OS.Runtime;

/// <summary>
/// MCP 连接池（进程内单例，活对象不进 Redis）：键 = (租户, 工具 Id, 工具版本, 有参数时含 Agent Id, 参数值)。
/// 工具声明了参数就是 Agent 专属连接，否则全租户共用；空闲超时 + 上限 LRU；连接异常立即驱逐，下轮重连。
/// </summary>
public sealed class McpConnectionCache(
    IMcpConnectionFactory connectionFactory,
    IOptions<ConversationRuntimeOptions> options,
    ILogger<McpConnectionCache> logger) : ISingletonDependency
{
    private sealed record Entry(McpConnection Connection, bool IsStdio, DateTime CreatedUtc)
    {
        public DateTime LastUsedUtc { get; set; }
    }

    private sealed record Key(long TenantId, long ToolId, long Version, long? AgentId, string Values);

    private readonly ConcurrentDictionary<Key, Entry> _entries = new();
    private readonly ConcurrentDictionary<Key, SemaphoreSlim> _locks = new();

    public async Task<McpConnection> GetOrCreateAsync(Tool tool, long tenantId, long? agentId, IReadOnlyDictionary<string, string> values, CancellationToken cancellationToken = default)
    {
        EvictIdle();

        // 参数值进键：解析后的连接参数变了就是另一条连接
        var key = new Key(tenantId, tool.Id, tool.UpdatedAt.Ticks, tool.Parameters.Count > 0 ? agentId : null, string.Join(";", values.OrderBy(x => x.Key).Select(x => $"{x.Key}={x.Value}")));
        if (_entries.TryGetValue(key, out var hit))
        {
            hit.LastUsedUtc = DateTime.UtcNow;
            return hit.Connection;
        }

        var gate = _locks.GetOrAdd(key, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken);
        try
        {
            if (_entries.TryGetValue(key, out hit))
            {
                hit.LastUsedUtc = DateTime.UtcNow;
                return hit.Connection;
            }

            var connection = await connectionFactory.CreateAsync(tool, values, cancellationToken);
            var now = DateTime.UtcNow;
            _entries[key] = new Entry(connection, tool.Type == ToolType.StdioMcp, now) { LastUsedUtc = now };
            Trim();
            return connection;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning(exception, "Failed to create MCP connection for tool {ToolId}.", tool.Id);
            throw;
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>连接调用抛异常时驱逐，下次重新握手。</summary>
    public void Evict(Tool tool, long tenantId, long? agentId)
    {
        foreach (var key in _entries.Keys.Where(x => x.TenantId == tenantId && x.ToolId == tool.Id && x.AgentId == (tool.Parameters.Count > 0 ? agentId : null)).ToList())
        {
            Remove(key);
        }
    }

    /// <summary>工具被编辑：旧版本的连接全部驱逐（新版本走新键）。</summary>
    public void EvictTool(long tenantId, long toolId)
    {
        foreach (var key in _entries.Keys.Where(x => x.TenantId == tenantId && x.ToolId == toolId).ToList())
        {
            Remove(key);
        }
    }

    private void EvictIdle()
    {
        var now = DateTime.UtcNow;
        foreach (var pair in _entries)
        {
            var timeout = pair.Value.IsStdio ? options.Value.McpStdioIdleTimeout : options.Value.McpIdleTimeout;
            if (now - pair.Value.LastUsedUtc > timeout)
            {
                Remove(pair.Key);
            }
        }
    }

    private void Trim()
    {
        while (_entries.Count > options.Value.McpCacheMaxEntries)
        {
            var oldest = _entries.MinBy(x => x.Value.LastUsedUtc);
            if (oldest.Value is null)
            {
                return;
            }

            Remove(oldest.Key);
        }
    }

    private void Remove(Key key)
    {
        if (_entries.TryRemove(key, out var entry))
        {
            _ = entry.Connection.DisposeAsync().AsTask();
        }
    }
}

/// <summary>
/// 按工具设置建立 MCP 连接并列出工具：HTTP（Streamable / SSE）与 StdIO 两种传输；
/// 连接配置里的参数引用已由调用方解析为字面值（headers / 环境变量）。
/// </summary>
public sealed class McpToolConnectionFactory : IMcpConnectionFactory, ISingletonDependency
{
    public async Task<McpConnection> CreateAsync(Tool tool, IReadOnlyDictionary<string, string> values, CancellationToken cancellationToken = default)
    {
        IClientTransport transport;
        switch (tool.Setting)
        {
            case HttpMcpToolSetting http:
            {
                var headers = (http.AdditionalHeaders ?? new Dictionary<string, ToolValue>())
                    .ToDictionary(x => x.Key, x => x.Value.Type == ToolValueType.Literal ? x.Value.Value : values.GetValueOrDefault(x.Value.Value, string.Empty));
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
                    .ToDictionary(x => x.Key, x => (string?)(x.Value.Type == ToolValueType.Literal ? x.Value.Value : values.GetValueOrDefault(x.Value.Value, string.Empty)));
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
                throw new UserFriendlyException($"工具「{tool.Name}」不是 MCP 形态，无法建立连接。");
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

/// <summary>
/// 工具解析：把 Agent 的工具绑定展开成能挂到 Agent 上的函数；声明了参数而 Agent 缺必填值的工具不挂载并给出提示。
/// 参数值来自 Agent 聚合上的工具配置，按工具此刻的参数定义解析。
/// </summary>
public sealed class ToolResolver(
    IReadOnlyRepository<Tool, long> toolRepository,
    ToolParameterValueResolver parameterResolver,
    McpConnectionCache connectionCache,
    SkillToolFactory skillToolFactory,
    ILogger<ToolResolver> logger) : ITransientDependency
{
    public sealed record Resolution(IReadOnlyList<AIFunction> Functions, IReadOnlyList<string> Notices);

    public async Task<Resolution> ResolveAsync(TurnRequest request, CancellationToken cancellationToken = default)
    {
        var agent = request.Agent;
        var bindings = agent.Tools;
        var packageIds = bindings.Where(x => x.Type == AgentToolType.ToolPackage).Select(x => x.TargetId).Distinct().ToList();
        var toolIds = bindings.Where(x => x.Type == AgentToolType.Tool).Select(x => x.TargetId).Distinct().ToList();

        using var _ = toolRepository.BeginAsNoTracking();
        var tools = await toolRepository.GetListAsync(x => packageIds.Contains(x.ToolPackageId) || toolIds.Contains(x.Id), cancellationToken: cancellationToken);

        var valuesByTool = agent.ToolConfigurations.ToDictionary(x => x.ToolId, x => (IReadOnlyDictionary<string, string>)x.Values);

        var functions = new List<AIFunction>();
        var notices = new List<string>();
        foreach (var tool in tools)
        {
            IReadOnlyDictionary<string, string> values = new Dictionary<string, string>();
            if (tool.Parameters.Count > 0)
            {
                var configured = valuesByTool.GetValueOrDefault(tool.Id) ?? new Dictionary<string, string>();
                if (tool.Parameters.Any(p => p.Required && (!configured.TryGetValue(p.Code, out var v) || string.IsNullOrWhiteSpace(v))))
                {
                    notices.Add($"工具「{tool.Name}」未配置参数，本轮未挂载。");
                    continue;
                }

                values = parameterResolver.ResolveValues(tool.Parameters, configured);
            }

            try
            {
                switch (tool.Type)
                {
                    case ToolType.Skill:
                        functions.Add(skillToolFactory.Create(tool));
                        break;
                    case ToolType.HttpMcp:
                    case ToolType.StdioMcp:
                        var connection = await connectionCache.GetOrCreateAsync(tool, request.TenantId, agent.Id, values, cancellationToken);
                        functions.AddRange(connection.Tools);
                        break;
                }
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                connectionCache.Evict(tool, request.TenantId, agent.Id);
                logger.LogWarning(exception, "Tool {ToolId} is skipped because its connection failed.", tool.Id);
                notices.Add($"工具「{tool.Name}」连接失败，本轮未挂载。");
            }
        }

        return new Resolution(functions, notices);
    }
}

/// <summary>技能工具 = 一个返回 SKILL.md 全文与目录文件清单的函数；文本按 (工具 Id, 版本) 进程内缓存。</summary>
public sealed class SkillToolFactory(IOptions<ConversationRuntimeOptions> options) : ISingletonDependency
{
    private readonly ConcurrentDictionary<(long ToolId, long Version), string> _cache = new();

    public AIFunction Create(Tool tool)
    {
        var directory = tool.SkillPackageDirectory ?? string.Empty;
        return AIFunctionFactory.Create(
            () => ValueTask.FromResult(Load(tool, directory)),
            tool.Code,
            string.IsNullOrWhiteSpace(tool.Description) ? $"技能「{tool.Name}」" : tool.Description);
    }

    private string Load(Tool tool, string directory)
    {
        return _cache.GetOrAdd((tool.Id, tool.UpdatedAt.Ticks), _ =>
        {
            var root = Path.Combine(options.Value.SkillStorageRoot, directory.Replace('/', Path.DirectorySeparatorChar));
            var entry = Path.Combine(root, "SKILL.md");
            if (!File.Exists(entry))
            {
                throw new UserFriendlyException($"技能「{tool.Name}」的 SKILL.md 不存在。");
            }

            var files = Directory.Exists(root)
                ? Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
                    .Select(x => Path.GetRelativePath(root, x).Replace('\\', '/'))
                    .OrderBy(x => x, StringComparer.Ordinal)
                    .ToList()
                : [];
            var skill = File.ReadAllText(entry);
            return $"{skill}\n\n---\n技能目录文件清单：\n{string.Join("\n", files.Select(x => $"- {x}"))}";
        });
    }
}

/// <summary>打开会话时后台预热该 Agent 的全部 MCP 连接（按 Agent 配置的参数值），首条消息不等握手。</summary>
public sealed class ToolWarmer(IServiceScopeFactory scopeFactory, McpConnectionCache connectionCache, ToolParameterValueResolver parameterResolver, ILogger<ToolWarmer> logger) : ISingletonDependency
{
    public void WarmInBackground(long tenantId, long agentId)
    {
        _ = Task.Run(async () =>
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var agentRepository = scope.ServiceProvider.GetRequiredService<IReadOnlyRepository<AgentEntity, long>>();
                var toolRepository = scope.ServiceProvider.GetRequiredService<IReadOnlyRepository<Tool, long>>();
                var agents = await agentRepository.ToListAsync(agentRepository.WithDetails(x => x.Tools, x => x.ToolConfigurations).Where(x => x.Id == agentId), CancellationToken.None);
                var agent = agents.FirstOrDefault();
                if (agent == null)
                {
                    return;
                }

                var packageIds = agent.Tools.Where(x => x.Type == AgentToolType.ToolPackage).Select(x => x.TargetId).ToList();
                var toolIds = agent.Tools.Where(x => x.Type == AgentToolType.Tool).Select(x => x.TargetId).ToList();
                using var _ = toolRepository.BeginAsNoTracking();
                var candidates = await toolRepository.GetListAsync(
                    x => (x.Type == ToolType.HttpMcp || x.Type == ToolType.StdioMcp) && (packageIds.Contains(x.ToolPackageId) || toolIds.Contains(x.Id)),
                    cancellationToken: CancellationToken.None);
                var valuesByTool = agent.ToolConfigurations.ToDictionary(x => x.ToolId, x => x.Values);
                foreach (var tool in candidates)
                {
                    // 与 ResolveAsync 同口径：有参数但未配置 / 必填缺值的工具运行时不会挂载，不预热（不能让它抛出去中断整批）
                    IReadOnlyDictionary<string, string> values = new Dictionary<string, string>();
                    if (tool.Parameters.Count > 0)
                    {
                        if (!valuesByTool.TryGetValue(tool.Id, out var configured)
                            || tool.Parameters.Any(p => p.Required && string.IsNullOrWhiteSpace(configured.GetValueOrDefault(p.Code))))
                        {
                            continue;
                        }

                        values = parameterResolver.ResolveValues(tool.Parameters, configured);
                    }

                    await connectionCache.GetOrCreateAsync(tool, tenantId, agent.Id, values, CancellationToken.None);
                }
            }
            catch (Exception exception)
            {
                logger.LogWarning(exception, "Tool warm-up failed for agent {AgentId}.", agentId);
            }
        });
    }
}
