using Cike.Data.Domain.Repositories;
using Cike.MultiTenancy;
using Cike.OS.Domain.Entities;
using Cike.OS.Domain.Shared.Enums;
using Cike.OS.Domain.Shared.ValueObjects;
using Cike.OS.EntityFrameworkCore;
using Cike.OS.Runtime;
using Cike.OS.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.AI;
using Xunit;

namespace Cike.OS.Tests;

public class EntityConfigurationSmokeTests : IClassFixture<CikeOSTestHost>
{
    private readonly CikeOSTestHost _host;

    public EntityConfigurationSmokeTests(CikeOSTestHost host)
    {
        _host = host;
    }

    [Fact]
    public void Tool_DerivedQueryProperties_AreNotMappedByConvention()
    {
        // IsSkill / SkillPackageDirectory 是聚合上的查询属性（只读、无后备字段），EF 按约定不映射；
        // 一旦有人给它们加 setter 或引入了批量映射约定，这里会先报出来，避免悄悄多出两列
        using var scope = _host.CreateScope();
        var entityType = scope.ServiceProvider.GetRequiredService<CikeOSDbContext>().Model.FindEntityType(typeof(Tool))!;

        Assert.Null(entityType.FindProperty(nameof(Tool.IsSkill)));
        Assert.Null(entityType.FindProperty(nameof(Tool.SkillPackageDirectory)));
        Assert.NotNull(entityType.FindProperty(nameof(Tool.Type)));
    }

    [Fact]
    public async Task Agent_AsAggregateRoot_GetsIdTenant_AndSoftDeletesToolsAndConfigurations()
    {
        // Agent 是聚合根，Agent 工具与工具配置是它聚合内的子实体：随 Agent 保存时各自拿到 Id、写入租户与外键；加载用通用仓储的一级预加载
        const long tenantId = 7;
        long agentId;
        long removedToolId;
        long keptToolId;
        long removedConfigurationId;
        long keptConfigurationId;

        using (var scope = _host.CreateScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<CikeOSDbContext>();
            using var _ = scope.ServiceProvider.GetRequiredService<ICurrentTenant>().Change(tenantId);

            var agent = AgentEntity.Create(
                "Smoke agent",
                null,
                "You are a helpful assistant.",
                new AgentOptions
                {
                    Temperature = 0.7f,
                    MaxOutputTokens = 2048,
                    StopSequences = ["END"],
                    // M.E.AI 的多态对象（$type 判别）与枚举都要能随 json 列 round-trip
                    ToolMode = ChatToolMode.Auto,
                    Reasoning = new ReasoningOptions { Effort = ReasoningEffort.High },
                },
                [
                    AgentTool.Create(AgentToolType.ToolPackage, 11),
                    AgentTool.Create(AgentToolType.Tool, 22),
                ]);
            agent.SyncToolConfigurations(
            [
                AgentToolConfiguration.Create(22, new Dictionary<string, string> { ["ak"] = "v\"alue;=1", ["中文"] = "值" }),
                AgentToolConfiguration.Create(33, new Dictionary<string, string> { ["x"] = "y" }),
            ]);
            dbContext.Add(agent);
            await dbContext.SaveChangesAsync();

            // 同一条绑定 / 同一个工具的配置只能出现一次是聚合内不变量
            Assert.Throws<UserFriendlyException>(() => agent.SyncTools(
            [
                AgentTool.Create(AgentToolType.Tool, 22),
                AgentTool.Create(AgentToolType.Tool, 22),
            ]));
            Assert.Throws<UserFriendlyException>(() => agent.SyncToolConfigurations(
            [
                AgentToolConfiguration.Create(22, []),
                AgentToolConfiguration.Create(22, []),
            ]));
            // 聚合根与它的子实体随保存各自拿到雪花 Id、写入租户与外键
            agentId = agent.Id;
            removedToolId = agent.Tools[0].Id;
            keptToolId = agent.Tools[1].Id;
            removedConfigurationId = agent.ToolConfigurations[0].Id;
            keptConfigurationId = agent.ToolConfigurations[1].Id;
            Assert.True(agentId > 0);
            Assert.Equal(tenantId, agent.TenantId);
            Assert.All(agent.Tools, x =>
            {
                Assert.True(x.Id > 0);
                Assert.Equal((tenantId, agentId), (x.TenantId, x.AgentId));
            });
            Assert.All(agent.ToolConfigurations, x =>
            {
                Assert.True(x.Id > 0);
                Assert.Equal((tenantId, agentId), (x.TenantId, x.AgentId));
            });
        }

        using (var scope = _host.CreateScope())
        {
            using var _ = scope.ServiceProvider.GetRequiredService<ICurrentTenant>().Change(tenantId);

            // 通用仓储的一级预加载：Agent 连同它的工具与配置一次查全；json 列读回
            var repository = scope.ServiceProvider.GetRequiredService<IRepository<AgentEntity, long>>();
            var loaded = Assert.Single(await repository.ToListAsync(
                repository.WithDetails(x => x.Tools, x => x.ToolConfigurations).Where(x => x.Id == agentId)));
            Assert.Equal(2, loaded.Tools.Count);
            Assert.All(loaded.Tools, x => Assert.Equal((tenantId, agentId), (x.TenantId, x.AgentId)));
            Assert.Equal(0.7f, loaded.Options.Temperature);
            Assert.Equal("END", Assert.Single(loaded.Options.StopSequences!));
            Assert.IsType<AutoChatToolMode>(loaded.Options.ToolMode);
            Assert.Equal(ReasoningEffort.High, loaded.Options.Reasoning!.Effort);
            // 值字典（含特殊字符与中文）从 json 列 round-trip
            var configuration = Assert.Single(loaded.ToolConfigurations, x => x.ToolId == 22);
            Assert.Equal("v\"alue;=1", configuration.Values["ak"]);
            Assert.Equal("值", configuration.Values["中文"]);

            // 同步只留一条工具与一条配置：被移除的条目在保存时转软删
            loaded.SyncTools([AgentTool.Create(AgentToolType.Tool, 22)]);
            loaded.SyncToolConfigurations([AgentToolConfiguration.Create(22, new Dictionary<string, string> { ["ak"] = "new" })]);
            await repository.UpdateAsync(loaded);

            // 删 Agent：它和仍在名下的工具 / 配置一并软删
            await repository.DeleteAsync(loaded);
        }

        using (var scope = _host.CreateScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<CikeOSDbContext>();

            Assert.True((await dbContext.Agents.IgnoreQueryFilters().SingleAsync(x => x.Id == agentId)).IsDeleted);

            var tools = await dbContext.AgentTools.IgnoreQueryFilters()
                .Where(x => x.AgentId == agentId)
                .ToListAsync();
            Assert.Equal(2, tools.Count);
            Assert.All(tools, x => Assert.True(x.IsDeleted));
            Assert.Contains(tools, x => x.Id == removedToolId);
            Assert.Contains(tools, x => x.Id == keptToolId);

            var configurations = await dbContext.AgentToolConfigurations.IgnoreQueryFilters()
                .Where(x => x.AgentId == agentId)
                .ToListAsync();
            Assert.Equal(2, configurations.Count);
            Assert.All(configurations, x => Assert.True(x.IsDeleted));
            Assert.Contains(configurations, x => x.Id == removedConfigurationId);
            Assert.Contains(configurations, x => x.Id == keptConfigurationId);
        }
    }

    [Fact]
    public async Task Conversation_TurnAggregate_RoundTrip_AndRegenerateSoftDeletesEvents()
    {
        // 轮次是聚合根、轮次消息是子实体：随轮次保存各自拿到雪花 Id、写入租户与外键；Contents 的 M.E.AI 多态内容要能随 json 列 round-trip；
        // 重新生成移除的事件在保存时转软删；会话文件归属会话可空
        const long tenantId = 7;
        long turnId;
        long removedEventId;

        using (var scope = _host.CreateScope())
        {
            using var _ = scope.ServiceProvider.GetRequiredService<ICurrentTenant>().Change(tenantId);

            var conversation = Conversation.Create(1, "Smoke conversation");
            conversation.AdvanceSummary("早期摘要", 3);
            var repository = scope.ServiceProvider.GetRequiredService<IRepository<Conversation, long>>();
            await repository.InsertAsync(conversation);

            var file = ConversationFile.Create("user-1", "report.pdf", "application/pdf", 1024);
            file.SetStoragePath("7/202611/1.pdf");
            file.AttachTo(conversation.Id);
            var fileRepository = scope.ServiceProvider.GetRequiredService<IRepository<ConversationFile, long>>();
            await fileRepository.InsertAsync(file);

            var turn = ConversationMessage.Create(conversation.Id, 4, 11, "gpt-4o", ReasoningEffort.Low);
            turn.AppendEvent(ConversationMessageEvent.Create(ChatRole.User,
            [
                new TextContent("看看这张图"),
                ContentHydrator.FileRef(file.Id, file.MimeType),
            ]));
            turn.AppendEvent(ConversationMessageEvent.Create(ChatRole.Assistant,
            [
                new TextReasoningContent("想一想"),
                new FunctionCallContent("call-1", "lookup", new Dictionary<string, object?> { ["q"] = "x" }),
            ], "msg-1"));
            turn.AppendEvent(ConversationMessageEvent.Create(ChatRole.Tool, [new FunctionResultContent("call-1", "ok")], null, 120));
            var turnRepository = scope.ServiceProvider.GetRequiredService<IRepository<ConversationMessage, long>>();
            await turnRepository.InsertAsync(turn);
            turnId = turn.Id;
            removedEventId = turn.Events[1].Id;

            Assert.True(turnId > 0);
            Assert.Equal(tenantId, turn.TenantId);
            Assert.All(turn.Events, x => Assert.Equal((tenantId, turnId), (x.TenantId, x.ConversationMessageId)));
            Assert.Equal([1, 2, 3], turn.Events.Select(x => x.Sequence).ToList());
        }

        using (var scope = _host.CreateScope())
        {
            using var _ = scope.ServiceProvider.GetRequiredService<ICurrentTenant>().Change(tenantId);

            var repository = scope.ServiceProvider.GetRequiredService<IRepository<ConversationMessage, long>>();
            var turn = Assert.Single(await repository.ToListAsync(repository.WithDetails(x => x.Events).Where(x => x.Id == turnId)));
            Assert.Equal(ReasoningEffort.Low, turn.ReasoningEffort);
            Assert.Equal(3, turn.Events.Count);
            var user = turn.Events[0];
            Assert.Equal("看看这张图", Assert.IsType<TextContent>(user.Contents[0]).Text);
            Assert.Equal("cikefile", Assert.IsType<UriContent>(user.Contents[1]).Uri.Scheme);
            var assistant = turn.Events[1];
            Assert.Equal("想一想", Assert.IsType<TextReasoningContent>(assistant.Contents[0]).Text);
            Assert.Equal("lookup", Assert.IsType<FunctionCallContent>(assistant.Contents[1]).Name);
            Assert.Equal("msg-1", assistant.MessageId);
            var result = turn.Events[2];
            Assert.Equal(120, result.Duration);
            Assert.Equal("ok", Assert.IsType<FunctionResultContent>(result.Contents[0]).Result?.ToString());

            // 已完成的轮次可以重新生成：只留用户消息，状态回进行中；此时再追加没有配对调用的工具结果会被聚合拒绝
            turn.Complete();
            turn.ResetForRegenerate();
            Assert.Equal(ConversationMessageStatus.InProgress, turn.Status);
            Assert.Throws<UserFriendlyException>(() => turn.AppendEvent(
                ConversationMessageEvent.Create(ChatRole.Tool, [new FunctionResultContent("call-9", "x")])));
            await repository.UpdateAsync(turn);
        }

        using (var scope = _host.CreateScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<CikeOSDbContext>();
            using var _ = scope.ServiceProvider.GetRequiredService<ICurrentTenant>().Change(tenantId);
            var removed = await dbContext.ConversationMessageEvents.IgnoreQueryFilters().SingleAsync(x => x.Id == removedEventId);
            Assert.True(removed.IsDeleted);
            var rows = await dbContext.ConversationMessageEvents.IgnoreQueryFilters().Where(x => x.ConversationMessageId == turnId).ToListAsync();
            Assert.Equal(3, rows.Count);
            Assert.True(Assert.Single(rows, x => !x.IsDeleted).Contents.Count > 0);
            Assert.Equal(1, await dbContext.ConversationMessageEvents.CountAsync(x => x.ConversationMessageId == turnId));

            var conversation = await dbContext.Conversations.AsNoTracking().SingleAsync(x => x.TenantId == tenantId && x.Title == "Smoke conversation");
            Assert.Equal(("早期摘要", 3L), (conversation.Summary, conversation.SummaryUpToSequence));

            var orphan = await dbContext.ConversationFiles.AsNoTracking().SingleAsync(x => x.UploaderId == "user-1");
            Assert.Equal(conversation.Id, orphan.ConversationId);
        }
    }

    [Fact]
    public async Task ModelProvider_AsAggregateRoot_GetsIdTenant_AndSoftDeletesModels()
    {
        // 模型提供方是聚合根，模型是它聚合内的子实体：随提供方保存时各自拿到 Id、写入租户与外键；加载用通用仓储的一级预加载
        const long tenantId = 7;
        long providerId;
        long removedModelId;
        long keptModelId;

        using (var scope = _host.CreateScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<CikeOSDbContext>();
            using var _ = scope.ServiceProvider.GetRequiredService<ICurrentTenant>().Change(tenantId);

            var provider = ModelProvider.Create(
                "Smoke provider",
                ModelProviderProtocol.OpenAIChatCompletion,
                "https://api.openai.com/v1",
                "sk-test",
                new OpenAIChatCompletionModelProviderSetting { Organization = "org-1" },
                [
                    ModelEntity.Create("gpt-4o", "OpenAI flagship model", [1, 1]),
                    ModelEntity.Create("gpt-4o-mini", null, null),
                ]);
            dbContext.Add(provider);
            await dbContext.SaveChangesAsync();

            // 标签引用去重是聚合内不变量
            Assert.Equal([1L], provider.Models[0].TagIds);
            // 聚合根与它的子实体随保存各自拿到雪花 Id、写入租户与外键
            providerId = provider.Id;
            removedModelId = provider.Models[0].Id;
            keptModelId = provider.Models[1].Id;
            Assert.True(providerId > 0);
            Assert.Equal(tenantId, provider.TenantId);
            Assert.All(provider.Models, x =>
            {
                Assert.True(x.Id > 0);
                Assert.Equal((tenantId, providerId), (x.TenantId, x.ModelProviderId));
            });
        }

        using (var scope = _host.CreateScope())
        {
            using var _ = scope.ServiceProvider.GetRequiredService<ICurrentTenant>().Change(tenantId);

            // 通用仓储的一级预加载：提供方连同它的模型一次查全
            var repository = scope.ServiceProvider.GetRequiredService<IRepository<ModelProvider, long>>();
            var loaded = Assert.Single(await repository.ToListAsync(
                repository.WithDetails(x => x.Models).Where(x => x.Id == providerId)));
            Assert.Equal(2, loaded.Models.Count);
            Assert.All(loaded.Models, x => Assert.Equal((tenantId, providerId), (x.TenantId, x.ModelProviderId)));
            var setting = Assert.IsType<OpenAIChatCompletionModelProviderSetting>(loaded.Setting);
            Assert.Equal("org-1", setting.Organization);

            // 同步模型只留一条：被移除的模型在保存时转软删
            loaded.SyncModels([ModelEntity.Create("gpt-4o-mini", null, null)]);
            await repository.UpdateAsync(loaded);

            // 删提供方：它和仍在名下的模型一并软删
            await repository.DeleteAsync(loaded);
        }

        using (var scope = _host.CreateScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<CikeOSDbContext>();

            Assert.True((await dbContext.ModelProviders.IgnoreQueryFilters().SingleAsync(x => x.Id == providerId)).IsDeleted);

            var models = await dbContext.Models.IgnoreQueryFilters()
                .Where(x => x.ModelProviderId == providerId)
                .ToListAsync();
            Assert.Equal(2, models.Count);
            Assert.All(models, x => Assert.True(x.IsDeleted));
            Assert.Contains(models, x => x.Id == removedModelId);
            Assert.Contains(models, x => x.Id == keptModelId);
        }
    }

    [Fact]
    public async Task Tool_Domain_RoundTrip()
    {
        long toolId;

        using (var scope = _host.CreateScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<CikeOSDbContext>();

            var category = ToolPackageCategory.Create("生产力");
            dbContext.Add(category);
            await dbContext.SaveChangesAsync();

            var package = ToolPackage.Create(
                "smoke-package", "Smoke package", "Tool package round trip", "icon", "# readme", category.Id, ToolPackageStatus.Published);
            dbContext.Add(package);
            await dbContext.SaveChangesAsync();

            var tool = Tool.Create(
                "smoke-tool",
                "Smoke tool",
                "Tool round trip",
                ToolType.HttpMcp,
                package.Id,
                [
                    new ToolParameterDefinition
                    {
                        Code = "ak",
                        Name = "Access key",
                        Required = true,
                        Sensitive = true,
                    },
                ],
                new HttpMcpToolSetting
                {
                    Name = "Smoke MCP",
                    Endpoint = "http://localhost:5000/mcp",
                    ConnectionTimeout = TimeSpan.FromSeconds(15),
                    MaxReconnectionAttempts = 3,
                });
            dbContext.Add(tool);
            await dbContext.SaveChangesAsync();
            toolId = tool.Id;
        }

        using (var scope = _host.CreateScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<CikeOSDbContext>();

            var tool = await dbContext.Tools.AsNoTracking().SingleAsync(x => x.Id == toolId);
            Assert.Equal(ToolType.HttpMcp, tool.Type);

            var setting = Assert.IsType<HttpMcpToolSetting>(tool.Setting);
            Assert.Equal("Smoke MCP", setting.Name);
            Assert.Equal("http://localhost:5000/mcp", setting.Endpoint);
            Assert.Equal(TimeSpan.FromSeconds(15), setting.ConnectionTimeout);
            Assert.Equal(3, setting.MaxReconnectionAttempts);

            var parameter = Assert.Single(tool.Parameters);
            Assert.Equal("ak", parameter.Code);
            Assert.True(parameter.Required);
            Assert.True(parameter.Sensitive);
        }
    }
}
