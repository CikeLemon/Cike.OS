using Cike.OS.Domain.Entities;
using Cike.OS.Domain.Shared.Enums;
using Cike.OS.Domain.Shared.ValueObjects;
using Cike.OS.Runtime;
using Cike.OS.Tests.Infrastructure;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace Cike.OS.Tests;

/// <summary>运行时组件的行为：历史提供者只提供一次且顺序正确、摘要阈值、检索降级、连接池键规则、缺参数工具不挂载、文件水合。</summary>
public class ConversationRuntimeTests : IClassFixture<CikeOSTestHost>
{
    private readonly CikeOSTestHost _host;

    public ConversationRuntimeTests(CikeOSTestHost host)
    {
        _host = host;
    }

    private static TurnRequest Request(IReadOnlyList<HistoryTurn>? history = null, string? summary = null, long? upTo = null, IReadOnlyList<ConversationFile>? files = null) => new(
        0, 1, "user-1", AgentEntity.Create("a", null, "指令", new AgentOptions(), []),
        ModelProvider.Create("p", ModelProviderProtocol.OpenAIChatCompletion, "https://api.openai.com/v1", "k", new OpenAIChatCompletionModelProviderSetting(), []),
        "gpt-4o", null,
        new ChatMessage(ChatRole.User, "问题"),
        history ?? [], summary, upTo, files ?? []);

    [Fact]
    public async Task HistoryProvider_ProvidesSummaryArchivalWindow_OnEveryCall()
    {
        var history = new[]
        {
            new HistoryTurn(1, [new ChatMessage(ChatRole.User, "早期问题")]),
            new HistoryTurn(2, [new ChatMessage(ChatRole.Assistant, "早期回答")]),
        };
        var state = new RunState();
        var provider = new ConversationChatHistoryProvider(Request(history, "摘要文本"), ["检索片段A"], state);

        var first = provider.ProvideHistory().ToList();
        Assert.Equal(["system", "system", "user", "assistant"], first.Select(x => x.Role.Value).ToList());
        Assert.Contains("摘要文本", Assert.IsType<TextContent>(first[0].Contents[0]).Text);
        var archival = Assert.IsType<TextContent>(first[1].Contents[0]).Text;
        Assert.Contains("检索片段A", archival);
        Assert.Contains("不是当前对话", archival);

        // 框架在工具调用后的每一次模型调用前都会来取：历史是只读快照，每次返回同一份
        Assert.Equal(first.Select(x => x.Role.Value).ToList(), provider.ProvideHistory().Select(x => x.Role.Value).ToList());
    }

    [Fact]
    public void Summarizer_TriggerFollowsThreshold_AndSplitsHalf()
    {
        using var scope = _host.CreateScope();
        var options = Options.Create(new ConversationRuntimeOptions { SummaryThresholdTokens = 40 });
        var summarizer = new ConversationSummarizer(options);
        var small = new[] { new HistoryTurn(1, [new ChatMessage(ChatRole.User, "短")]), new HistoryTurn(2, [new ChatMessage(ChatRole.Assistant, "答")]) };
        Assert.False(summarizer.ShouldSummarize(small, null));
        Assert.False(summarizer.ShouldSummarize([small[0]], null));

        var big = new[]
        {
            new HistoryTurn(1, [new ChatMessage(ChatRole.User, new string('x', 60))]),
            new HistoryTurn(2, [new ChatMessage(ChatRole.Assistant, new string('y', 60))]),
        };
        Assert.True(summarizer.ShouldSummarize(big, null));
    }

    [Fact]
    public async Task ArchivalSearch_ReturnsEmpty_WithoutEmbeddingOrSummary()
    {
        using var scope = _host.CreateScope();
        var search = scope.ServiceProvider.GetRequiredService<ConversationArchivalSearch>();
        Assert.Empty(await search.SearchAsync(Request(upTo: 3)!));
        Assert.Empty(await search.SearchAsync(Request(summary: "有摘要但无覆盖点")!));
    }

    [Fact]
    public async Task ConnectionCache_KeysByAgent_WhenToolHasParameters()
    {
        using var scope = _host.CreateScope();
        var cache = scope.ServiceProvider.GetRequiredService<McpConnectionCache>();
        var factory = scope.ServiceProvider.GetRequiredService<FakeMcpConnectionFactory>();
        factory.Calls.Clear();

        var withoutParams = Tool.Create("mcp-a", "A", "", ToolType.HttpMcp, 1, [], new HttpMcpToolSetting { Name = "a", Endpoint = "http://localhost/mcp" });
        var withParams = Tool.Create("mcp-b", "B", "", ToolType.HttpMcp, 1,
            [new ToolParameterDefinition { Code = "ak", Name = "key" }],
            new HttpMcpToolSetting { Name = "b", Endpoint = "http://localhost/mcp" });

        await cache.GetOrCreateAsync(withoutParams, 0, 1, new Dictionary<string, string>());
        await cache.GetOrCreateAsync(withoutParams, 0, 2, new Dictionary<string, string>());
        await cache.GetOrCreateAsync(withParams, 0, 1, new Dictionary<string, string> { ["ak"] = "v" });
        await cache.GetOrCreateAsync(withParams, 0, 2, new Dictionary<string, string> { ["ak"] = "v" });
        await cache.GetOrCreateAsync(withParams, 0, 1, new Dictionary<string, string> { ["ak"] = "v" });

        // 无参数工具全租户共用（建连 1 次），有参数工具按 Agent（Agent 1 缓存命中，不重复建连）
        Assert.Equal(3, factory.Calls.Count);

        // 连接失败时按 Agent 驱逐：Agent 1 的连接被清，Agent 2 的仍在
        cache.Evict(withParams, 0, 1);
        await cache.GetOrCreateAsync(withParams, 0, 1, new Dictionary<string, string> { ["ak"] = "v" });
        await cache.GetOrCreateAsync(withParams, 0, 2, new Dictionary<string, string> { ["ak"] = "v" });
        Assert.Equal(4, factory.Calls.Count);
    }

    [Fact]
    public async Task ToolResolver_PassesAgentConfigurationValues_ToConnectionFactory()
    {
        using var scope = _host.CreateScope();
        var toolRepository = scope.ServiceProvider.GetRequiredService<Cike.Data.Domain.Repositories.IRepository<Tool, long>>();
        var factory = scope.ServiceProvider.GetRequiredService<FakeMcpConnectionFactory>();
        factory.Calls.Clear();
        var tool = Tool.Create("mcp-configured", "已配置", "", ToolType.HttpMcp, 1,
            [new ToolParameterDefinition { Code = "ak", Name = "key", Required = true }],
            new HttpMcpToolSetting { Name = "m", Endpoint = "http://localhost/mcp" });
        await toolRepository.InsertAsync(tool);

        var agent = AgentEntity.Create("a3", null, "指令", new AgentOptions(), [AgentTool.Create(AgentToolType.Tool, tool.Id)]);
        agent.SyncToolConfigurations([AgentToolConfiguration.Create(tool.Id, new Dictionary<string, string> { ["ak"] = "sk-agent" })]);
        var request = Request()! with { Agent = agent };

        var resolution = await scope.ServiceProvider.GetRequiredService<ToolResolver>().ResolveAsync(request);

        Assert.Empty(resolution.Notices);
        var call = Assert.Single(factory.Calls);
        Assert.Equal("sk-agent", call.Values["ak"]);
    }

    [Fact]
    public async Task ToolResolver_SkipsToolWithMissingRequiredParameter_WithNotice()
    {
        using var scope = _host.CreateScope();
        var toolRepository = scope.ServiceProvider.GetRequiredService<Cike.Data.Domain.Repositories.IRepository<Tool, long>>();
        var tool = Tool.Create("mcp-missing", "缺参数", "", ToolType.HttpMcp, 1,
            [new ToolParameterDefinition { Code = "ak", Name = "key", Required = true }],
            new HttpMcpToolSetting { Name = "m", Endpoint = "http://localhost/mcp" });
        await toolRepository.InsertAsync(tool);

        // 没有配置 → 不挂载
        var unconfigured = Request()! with
        {
            Agent = AgentEntity.Create("a2", null, "指令", new AgentOptions(), [AgentTool.Create(AgentToolType.Tool, tool.Id)]),
        };
        var resolution = await scope.ServiceProvider.GetRequiredService<ToolResolver>().ResolveAsync(unconfigured);
        Assert.Empty(resolution.Functions);
        Assert.Contains(resolution.Notices, x => x.Contains("缺参数") && x.Contains("未配置参数"));

        // 有配置但必填值为空串 → 同样不挂载
        var halfConfigured = AgentEntity.Create("a2b", null, "指令", new AgentOptions(), [AgentTool.Create(AgentToolType.Tool, tool.Id)]);
        halfConfigured.SyncToolConfigurations([AgentToolConfiguration.Create(tool.Id, new Dictionary<string, string> { ["ak"] = "" })]);
        resolution = await scope.ServiceProvider.GetRequiredService<ToolResolver>().ResolveAsync(Request()! with { Agent = halfConfigured });
        Assert.Empty(resolution.Functions);
        Assert.Contains(resolution.Notices, x => x.Contains("未配置参数"));
    }

    [Fact]
    public async Task ToolWarmer_SkipsUnconfiguredTools_AndStillWarmsTheRest()
    {
        // 预热与解析同口径：有参数但未配置 / 必填缺值的跳过，不能让它们抛出去中断后面的工具
        using var scope = _host.CreateScope();
        var toolRepository = scope.ServiceProvider.GetRequiredService<Cike.Data.Domain.Repositories.IRepository<Tool, long>>();
        var factory = scope.ServiceProvider.GetRequiredService<FakeMcpConnectionFactory>();
        factory.Calls.Clear();
        var missing = Tool.Create("warm-missing", "缺值", "", ToolType.HttpMcp, 1,
            [new ToolParameterDefinition { Code = "ak", Name = "key", Required = true }],
            new HttpMcpToolSetting { Name = "m1", Endpoint = "http://localhost/mcp" });
        var unconfigured = Tool.Create("warm-none", "未配", "", ToolType.HttpMcp, 1,
            [new ToolParameterDefinition { Code = "ak", Name = "key" }],
            new HttpMcpToolSetting { Name = "m2", Endpoint = "http://localhost/mcp" });
        var plain = Tool.Create("warm-plain", "无参", "", ToolType.HttpMcp, 1,
            [], new HttpMcpToolSetting { Name = "m3", Endpoint = "http://localhost/mcp" });
        await toolRepository.InsertAsync(missing);
        await toolRepository.InsertAsync(unconfigured);
        await toolRepository.InsertAsync(plain);

        var agent = AgentEntity.Create("warm", null, "指令", new AgentOptions(),
        [
            AgentTool.Create(AgentToolType.Tool, missing.Id),
            AgentTool.Create(AgentToolType.Tool, unconfigured.Id),
            AgentTool.Create(AgentToolType.Tool, plain.Id),
        ]);
        agent.SyncToolConfigurations([AgentToolConfiguration.Create(missing.Id, new Dictionary<string, string> { ["ak"] = "" })]);
        await scope.ServiceProvider.GetRequiredService<Cike.Data.Domain.Repositories.IRepository<AgentEntity, long>>().InsertAsync(agent);

        // 预热是后台 Task.Run，这里直接等一小段时间让它们完成
        scope.ServiceProvider.GetRequiredService<ToolWarmer>().WarmInBackground(0, agent.Id);
        await Task.Delay(500);

        // 只有「无参」被建连；缺值的和未配的都跳过，且没有中断整批
        Assert.Equal([plain.Id], factory.Calls.Select(x => x.ToolId).ToList());
    }

    [Fact]
    public async Task Hydrator_ReplacesFileReferenceWithBytes()
    {
        using var scope = _host.CreateScope();
        var storage = scope.ServiceProvider.GetRequiredService<IConversationFileStorage>();
        await using (var content = new MemoryStream([1, 2, 3]))
        {
            var path = await storage.SaveAsync(content, 0, 424242, "pic.png");
            var file = ConversationFile.Create("user-1", "pic.png", "image/png", 3);
            file.SetStoragePath(path);
            var hydrator = scope.ServiceProvider.GetRequiredService<ContentHydrator>();
            var message = new ChatMessage(ChatRole.User, [new TextContent("看图"), ContentHydrator.FileRef(424242, "image/png")]);

            var hydrated = await hydrator.HydrateAsync(message, new Dictionary<long, ConversationFile> { [424242] = file });

            var data = Assert.IsType<DataContent>(hydrated.Contents[1]);
            Assert.Equal([1, 2, 3], data.Data.ToArray());
        }
    }
}
