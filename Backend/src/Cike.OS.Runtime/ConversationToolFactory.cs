using Tool = Cike.OS.Domain.Entities.Tool;
using Cike.OS.Domain.Shared.ValueObjects;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace Cike.OS.Runtime;

/// <summary>一次处理过程中交给模型的工具，以及使用它们的补充说明。用完后释放工具的连接。</summary>
public sealed class ConversationToolSet(IReadOnlyList<AIFunction> functions, string instructions, IReadOnlyList<IAsyncDisposable> clients) : IAsyncDisposable
{
    public IReadOnlyList<AIFunction> Functions { get; } = functions;

    /// <summary>与工具一起放进系统提示的说明，例如有哪些技能、怎么读取技能正文。</summary>
    public string Instructions { get; } = instructions;

    public async ValueTask DisposeAsync()
    {
        foreach (var client in clients)
        {
            await client.DisposeAsync();
        }
    }
}

/// <summary>
/// 把当前用户已启用的工具变成模型可调用的函数：
/// 技能类工具只把名称和描述放进说明，模型需要时调用 load_skill 读取正文；
/// MCP 工具连接对应的服务并列出它的工具；标了「调用前需确认」的工具包一层确认。连不上的工具跳过，不影响其它工具。
/// 标记接口自动注册。
/// </summary>
public interface IConversationToolFactory
{
    /// <summary>创建这一轮的工具。标了「调用前需确认」的工具包成需要审批的函数：模型要调用它时本次运行结束，等用户决定后再继续。每次工具调用结束时把耗时交给 onCalled。</summary>
    Task<ConversationToolSet> CreateAsync(IReadOnlyList<EnabledTool> tools, Action<string, TimeSpan> onCalled, CancellationToken ct = default);
}

public sealed class ConversationToolFactory(IOptions<RuntimeOptions> options, ILogger<ConversationToolFactory> logger)
    : IConversationToolFactory, ISingletonDependency
{
    public async Task<ConversationToolSet> CreateAsync(
        IReadOnlyList<EnabledTool> tools,
        Action<string, TimeSpan> onCalled,
        CancellationToken ct = default)
    {
        var functions = new List<AIFunction>();
        var clients = new List<IAsyncDisposable>();
        var skillNotes = new List<string>();
        var loadableSkills = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var tool in tools.Where(x => x.Enabled))
        {
            if (!HasRequiredValues(tool.Tool, tool.Values))
            {
                skillNotes.Add($"工具「{tool.Tool.Name}」缺少必填参数的值，本次没有加载。");
                continue;
            }

            try
            {
                switch (tool.Tool.Setting)
                {
                    case SkillToolSetting skill:
                        loadableSkills[tool.Tool.Name] = Path.Combine(options.Value.SkillStorageRoot, skill.Directory);
                        skillNotes.Add($"- {tool.Tool.Name}：{tool.Tool.Description}");
                        break;

                    case HttpMcpToolSetting http:
                        await AddMcpToolsAsync(functions, clients, tool.Values, tool.Tool.RequiresApproval, http, ct);
                        break;

                    case StdioMcpToolSetting stdio:
                        await AddMcpToolsAsync(functions, clients, tool.Values, tool.Tool.RequiresApproval, stdio, ct);
                        break;
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // 一个工具连不上不应该让整条回复失败：跳过它并告诉模型，其余工具照常使用
                logger.LogWarning(ex, "工具「{ToolName}」连接失败，本次没有加载。", tool.Tool.Name);
                skillNotes.Add($"工具「{tool.Tool.Name}」暂时无法使用（连接失败），本次没有加载。需要用到它时请直接告诉用户。");
            }
        }

        if (loadableSkills.Count > 0)
        {
            var names = string.Join("、", loadableSkills.Keys);
            skillNotes.Insert(0, $"你可以使用下面这些技能。需要某个技能的完整说明时，调用 load_skill 并传入技能名称：{names}");
            functions.Add(AIFunctionFactory.Create(
                (string skillName) => LoadSkill(loadableSkills, skillName),
                "load_skill",
                "读取一个技能的 SKILL.md 正文。参数 skillName 是技能名称。"));
        }

        // 每个函数都包一层计时，工具结果的耗时随事件保存
        return new ConversationToolSet(functions.Select(x => new TimedAIFunction(x, onCalled)).ToList(), string.Join(Environment.NewLine, skillNotes), clients);
    }

    private static string LoadSkill(Dictionary<string, string> skills, string skillName)
    {
        if (!skills.TryGetValue(skillName, out var directory))
        {
            return $"没有名为「{skillName}」的技能。";
        }

        var file = Path.GetFullPath(Path.Combine(directory, "SKILL.md"));
        return file.StartsWith(Path.GetFullPath(directory), StringComparison.Ordinal) && File.Exists(file)
            ? File.ReadAllText(file)
            : $"技能「{skillName}」没有可读取的说明文件。";
    }

    private static bool HasRequiredValues(Tool tool, IReadOnlyDictionary<string, string>? values) =>
        tool.Parameters.All(x => !x.Required || (values is not null && values.TryGetValue(x.Code, out var value) && !string.IsNullOrEmpty(value)));

    private async Task AddMcpToolsAsync(List<AIFunction> functions, List<IAsyncDisposable> clients, IReadOnlyDictionary<string, string>? values, bool requiresApproval, HttpMcpToolSetting setting, CancellationToken ct)
    {
        var headers = Resolve(setting.AdditionalHeaders, values);
        var transport = new HttpClientTransport(new HttpClientTransportOptions
        {
            Endpoint = new Uri(setting.Endpoint),
            AdditionalHeaders = headers,
            TransportMode = setting.TransportMode,
        });

        var client = await McpClient.CreateAsync(transport, new McpClientOptions { InitializationTimeout = setting.ConnectionTimeout }, loggerFactory: null, cancellationToken: ct);
        clients.Add(client);
        AddFunctions(functions, await client.ListToolsAsync(cancellationToken: ct), requiresApproval);
    }

    private async Task AddMcpToolsAsync(List<AIFunction> functions, List<IAsyncDisposable> clients, IReadOnlyDictionary<string, string>? values, bool requiresApproval, StdioMcpToolSetting setting, CancellationToken ct)
    {
        var transport = new StdioClientTransport(new StdioClientTransportOptions
        {
            Command = setting.Command,
            Arguments = setting.Arguments ?? [],
            WorkingDirectory = setting.WorkingDirectory,
            EnvironmentVariables = Resolve(setting.EnvironmentVariables, values).ToDictionary(x => x.Key, x => (string?)x.Value),
        });

        var client = await McpClient.CreateAsync(transport, new McpClientOptions { InitializationTimeout = TimeSpan.FromSeconds(30) }, loggerFactory: null, cancellationToken: ct);
        clients.Add(client);
        AddFunctions(functions, await client.ListToolsAsync(cancellationToken: ct), requiresApproval);
    }

    /// <summary>把 MCP 服务的工具变成函数；需要确认的工具用 MAF 的审批函数包一层，模型要调用它时由框架停下来等用户决定。</summary>
    private static void AddFunctions(List<AIFunction> functions, IEnumerable<McpClientTool> tools, bool requiresApproval)
    {
        foreach (var tool in tools)
        {
            // MCP SDK 2.x 里 McpClientTool 本身就是 AIFunction
            functions.Add(requiresApproval ? new ApprovalRequiredAIFunction(tool) : tool);
        }
    }

    /// <summary>解析工具值：字面量原样使用，参数引用换成用户填写的值。</summary>
    private static Dictionary<string, string> Resolve(IDictionary<string, ToolValue>? source, IReadOnlyDictionary<string, string>? values)
    {
        var result = new Dictionary<string, string>();
        if (source is null)
        {
            return result;
        }

        foreach (var (key, value) in source)
        {
            var resolved = value.Type == ToolValueType.ParameterReference
                ? values?.GetValueOrDefault(value.Value)
                : value.Value;

            if (!string.IsNullOrEmpty(resolved))
            {
                result[key] = resolved;
            }
        }

        return result;
    }
}

/// <summary>当前用户启用了的一个工具，以及用户为它填写的参数值。</summary>
public sealed record EnabledTool(Tool Tool, bool Enabled, IReadOnlyDictionary<string, string>? Values);
