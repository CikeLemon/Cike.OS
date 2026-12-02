using Cike.Data.Domain.Repositories;
using Cike.MultiTenancy;
using Cike.OS.Domain.Entities;
using Cike.OS.Domain.Shared.Enums;
using Cike.OS.EntityFrameworkCore;
using Cike.OS.Application.Memories.Extraction;
using Cike.OS.Memory;
using Cike.OS.Tests.Infrastructure;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Cike.OS.Tests;

/// <summary>
/// 后台提取 Handler：直接调 ExtractAsync（后台事件走 Channel，不等待消费）。
/// 用假 IChatClientFactory 脚本化模型输出，验证增 / 改 / 删落库、索引同步、区间过滤与租户恢复。
/// </summary>
public class MemoryExtractionTests : IClassFixture<CikeOSTestHost>
{
    private const long TenantId = 7;

    private readonly CikeOSTestHost _host;

    public MemoryExtractionTests(CikeOSTestHost host)
    {
        _host = host;
    }

    /// <summary>在事件指定的租户下执行并解析服务（模拟后台 Scope 里的恢复方式）。</summary>
    private async Task<ExtractMemoriesEventHandler> ExtractAsync(ExtractMemoriesEvent @event)
    {
        using var scope = _host.CreateScope();
        var handler = scope.ServiceProvider.GetRequiredService<ExtractMemoriesEventHandler>();
        await handler.ExtractAsync(@event, CancellationToken.None);
        return handler;
    }

    private async Task<ExtractMemoriesEvent> SeedAsync(int extraTurnSequence = 0)
    {
        long agentId;
        long conversationId;
        long existingId;
        using (var scope = _host.CreateScope())
        using (scope.ServiceProvider.GetRequiredService<ICurrentTenant>().Change(TenantId))
        {
            var agentCommand = new Cike.OS.Application.Agents.Commands.CreateAgentCommand(TestDataFactory.Agent(name: $"提取-{Guid.NewGuid():N}"));
            await scope.ServiceProvider.GetRequiredService<Cike.EventBus.Local.ILocalEventBus>().PublishAsync(agentCommand);
            agentId = agentCommand.Id;

            var conversation = Conversation.Create(agentId, "提取会话");
            await scope.ServiceProvider.GetRequiredService<IRepository<Conversation, long>>().InsertAsync(conversation);
            conversationId = conversation.Id;

            var entry = MemoryEntry.Create(42, agentId, MemoryType.Feedback, "旧偏好", null);
            await scope.ServiceProvider.GetRequiredService<IRepository<MemoryEntry, long>>().InsertAsync(entry);
            existingId = entry.Id;

            await AddTurnAsync(scope.ServiceProvider, conversationId, 1, ConversationMessageStatus.Completed,
                (ChatRole.User, "以后部署前先跑测试"),
                (ChatRole.Assistant, "好的，记住了。"));

            if (extraTurnSequence > 0)
            {
                await AddTurnAsync(scope.ServiceProvider, conversationId, (long)extraTurnSequence, ConversationMessageStatus.InProgress,
                    (ChatRole.User, "还没完成的轮次不应进提取"));
            }
        }

        var factory = _host.ServiceProvider.GetRequiredService<FakeChatClientFactory>();
        factory.CreateCount = 0;
        factory.ResponseText = $$"""
        {"changes":[
          {"operation":"add","type":"fact","content":"项目 Q1 迁移到 Milvus","existingId":null},
          {"operation":"update","type":"feedback","content":"部署前先跑测试","existingId":{{existingId}}},
          {"operation":"delete","type":"fact","content":"","existingId":999999}
        ]}
        """;

        return new ExtractMemoriesEvent(TenantId, 42, agentId, conversationId, 1, 2, 1, "glm-5.3");
    }

    private static async Task AddTurnAsync(IServiceProvider services, long conversationId, long sequence, ConversationMessageStatus status, params (ChatRole Role, string Text)[] events)
    {
        var turn = ConversationMessage.Create(conversationId, sequence, 1, "glm-5.3", null);
        foreach (var (role, text) in events)
        {
            turn.AppendEvent(ConversationMessageEvent.Create(role, [new TextContent(text)]));
        }

        if (status == ConversationMessageStatus.Completed)
        {
            turn.Complete();
        }

        await services.GetRequiredService<IRepository<ConversationMessage, long>>().InsertAsync(turn);
    }

    [Fact]
    public async Task Extract_AppliesAddUpdateDelete_AndSyncsIndex_UnderEventTenant()
    {
        var @event = await SeedAsync();

        await ExtractAsync(@event);

        using (var scope = _host.CreateScope())
        using (scope.ServiceProvider.GetRequiredService<ICurrentTenant>().Change(TenantId))
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<CikeOSDbContext>();
            var entries = await dbContext.MemoryEntries.AsNoTracking().Where(x => x.AgentId == @event.AgentId).ToListAsync();

            var added = Assert.Single(entries, x => x.Content == "项目 Q1 迁移到 Milvus");
            Assert.Equal(MemoryType.Fact, added.Type);
            Assert.Equal(TenantId, added.TenantId);
            Assert.Equal(42, added.UserId);
            Assert.Equal(@event.ConversationId, added.SourceConversationId);

            var updated = Assert.Single(entries, x => x.Content == "部署前先跑测试");
            Assert.Equal(MemoryType.Feedback, updated.Type);

            // 指向不存在条目的 delete 被跳过：只有新增与改写这两条
            Assert.Equal(2, entries.Count);

            var index = scope.ServiceProvider.GetRequiredService<IMemoryVectorIndex>();
            var scopeForIndex = new MemoryScope(TenantId, 42, @event.AgentId);
            Assert.Contains(await index.SearchAsync(scopeForIndex, "项目 Q1 迁移到 Milvus", 10, CancellationToken.None), hit => hit.Id == added.Id);
            Assert.Contains(await index.SearchAsync(scopeForIndex, "部署前先跑测试", 10, CancellationToken.None), hit => hit.Id == updated.Id);
        }

        Assert.Equal(1, _host.ServiceProvider.GetRequiredService<FakeChatClientFactory>().CreateCount);
    }

    [Fact]
    public async Task Extract_WithNoCompletedTurns_SkipsModelAndChangesNothing()
    {
        // 区间里只有未完成的轮次（序号 2）：不调模型、不落库
        var @event = await SeedAsync(extraTurnSequence: 2);
        @event = @event with { FromSequence = 2, ToSequence = 2 };

        var factory = _host.ServiceProvider.GetRequiredService<FakeChatClientFactory>();
        factory.CreateCount = 0;
        factory.ResponseText = """{"changes":[{"operation":"add","type":"fact","content":"不该出现","existingId":null}]}""";

        await ExtractAsync(@event);

        Assert.Equal(0, factory.CreateCount);
        using (var check = _host.CreateScope())
        using (check.ServiceProvider.GetRequiredService<ICurrentTenant>().Change(TenantId))
        {
            var dbContext = check.ServiceProvider.GetRequiredService<CikeOSDbContext>();
            Assert.False(await dbContext.MemoryEntries.AnyAsync(x => x.AgentId == @event.AgentId && x.SourceConversationId != null));
        }
    }

    [Fact]
    public async Task Extract_WithoutChatClientFactory_SkipsWithWarning()
    {
        var @event = await SeedAsync();

        // 事件 Handler 的 IChatClientFactory 是可选依赖：没有实现时记警告后返回，不抛
        using (var scope = _host.CreateScope())
        {
            var services = new ServiceCollection()
                .AddSingleton<IRepository<MemoryEntry, long>>(scope.ServiceProvider.GetRequiredService<IRepository<MemoryEntry, long>>())
                .AddSingleton(scope.ServiceProvider.GetRequiredService<IReadOnlyRepository<ConversationMessage, long>>())
                .AddSingleton(scope.ServiceProvider.GetRequiredService<IMemoryExtractor>())
                .AddSingleton(scope.ServiceProvider.GetRequiredService<IMemoryVectorIndex>())
                .AddSingleton(scope.ServiceProvider.GetRequiredService<ICurrentTenant>())
                .AddLogging();
            using var provider = services.BuildServiceProvider();
            var handler = ActivatorUtilities.CreateInstance<ExtractMemoriesEventHandler>(provider);
            await handler.ExtractAsync(@event, CancellationToken.None);
        }

        using (var check = _host.CreateScope())
        using (check.ServiceProvider.GetRequiredService<ICurrentTenant>().Change(TenantId))
        {
            var dbContext = check.ServiceProvider.GetRequiredService<CikeOSDbContext>();
            Assert.False(await dbContext.MemoryEntries.AnyAsync(x => x.AgentId == @event.AgentId && x.SourceConversationId != null));
        }
    }
}
