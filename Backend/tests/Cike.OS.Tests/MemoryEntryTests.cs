using Cike.Contracts.EntityDtos;
using Cike.Data.Domain.Repositories;
using Cike.MultiTenancy;
using Cike.OS.Application.Agents.Commands;
using Cike.OS.Application.Contracts.Agents.Dtos;
using Cike.OS.Application.Contracts.Memories.Dtos;
using Cike.OS.Application.Memories.Commands;
using Cike.OS.Application.Memories.Queries;
using Cike.OS.Domain.Entities;
using Cike.OS.Domain.Shared.Enums;
using Cike.OS.EntityFrameworkCore;
using Cike.OS.Memory;
using Cike.OS.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Cike.OS.Tests;

/// <summary>
/// 记忆条目用例：创建 / 更新 / 删除经命令 / 查询接缝验证，并回查语义向量索引确认同步；向量库用进程内实现、embedding 用确定性假实现。
/// 校验断言不在这里（FluentValidation 只在 HTTP 管线跑），在 MemoryEntryDtoValidatorTests / MemoryEntryHttpTests。
/// </summary>
public class MemoryEntryTests : IClassFixture<CikeOSTestHost>
{
    private readonly CikeOSTestHost _host;

    public MemoryEntryTests(CikeOSTestHost host)
    {
        _host = host;
    }

    /// <summary>切换环境租户（AsyncLocal 随异步链路流动，PublishAsync 内的租户过滤都会跟随）。</summary>
    private async Task WithTenantAsync(long tenantId, Func<Task> action)
    {
        using var scope = _host.CreateScope();
        using var _ = scope.ServiceProvider.GetRequiredService<ICurrentTenant>().Change(tenantId);
        await action();
    }

    private async Task<long> CreateAsync(long agentId, MemoryType type = MemoryType.Fact, string content = "用户偏好先看示例")
    {
        var command = new CreateMemoryEntryCommand(new CreateMemoryEntryDto { AgentId = agentId, Type = type, Content = content });
        await _host.PublishAsync(command);
        return command.Id;
    }

    private async Task<MemoryEntryDetailDto?> GetDetailAsync(long id)
    {
        var query = new GetMemoryEntryDetailQuery(id);
        await _host.PublishAsync(query);
        return query.Result;
    }

    private async Task<PagedResultDto<MemoryEntryItemDto>> GetPagedAsync(GetMemoryEntryPagedListRequestDto dto)
    {
        var query = new GetMemoryEntryPagedListQuery(dto);
        await _host.PublishAsync(query);
        return query.Result!;
    }

    private static GetMemoryEntryPagedListRequestDto Paging() => new() { Page = 1, PageSize = 10 };

    /// <summary>在该租户下用索引回查：命中即说明索引同步了。</summary>
    private async Task<List<SemanticHit>> SearchIndexAsync(long tenantId, long agentId, long? userId, string text)
    {
        using var scope = _host.CreateScope();
        using var _ = scope.ServiceProvider.GetRequiredService<ICurrentTenant>().Change(tenantId);
        var index = scope.ServiceProvider.GetRequiredService<IMemoryVectorIndex>();
        return await index.SearchAsync(new MemoryScope(tenantId, userId, agentId), text, 10, CancellationToken.None);
    }

    [Fact]
    public async Task Create_ThenDetailRoundTrips_AndIndexSearchable()
    {
        var agentId = await TestDataFactory.CreateAgentAsync(_host);

        var id = await CreateAsync(agentId, MemoryType.User, "用户喜欢先看例子再看理论");

        var detail = await GetDetailAsync(id);
        Assert.NotNull(detail);
        Assert.Equal("用户喜欢先看例子再看理论", detail!.Content);
        Assert.Equal(MemoryType.User, detail.Type);
        Assert.Equal(agentId, detail.AgentId);
        Assert.Null(detail.UserId);
        Assert.Null(detail.SourceConversationId);
        Assert.Equal((await TestDataFactory.GetAgentAsync(_host, agentId))!.Name, detail.AgentName);

        var hits = await SearchIndexAsync(0, agentId, null, "用户喜欢先看例子再看理论");
        Assert.Contains(hits, hit => hit.Id == id);
    }

    [Fact]
    public async Task Create_WithUnknownAgent_Throws_AndNothingStored()
    {
        var ex = await Assert.ThrowsAsync<UserFriendlyException>(() => CreateAsync(999999));

        Assert.Contains("Agent 不存在", ex.Message);
        var paged = await GetPagedAsync(new GetMemoryEntryPagedListRequestDto { AgentId = 999999, Page = 1, PageSize = 10 });
        Assert.Empty(paged.Items);
        Assert.Empty(await SearchIndexAsync(0, 999999, null, "用户偏好先看示例"));
    }

    [Fact]
    public async Task Update_RewritesTypeAndContent_AndIndexFollows()
    {
        var agentId = await TestDataFactory.CreateAgentAsync(_host);
        var id = await CreateAsync(agentId, MemoryType.Fact, "项目用 MySQL");

        await _host.PublishAsync(new UpdateMemoryEntryCommand(id, new UpdateMemoryEntryDto { Type = MemoryType.Project, Content = "项目 Q1 迁移到 Milvus" }));

        var detail = await GetDetailAsync(id);
        Assert.Equal(MemoryType.Project, detail!.Type);
        Assert.Equal("项目 Q1 迁移到 Milvus", detail.Content);

        Assert.Contains(await SearchIndexAsync(0, agentId, null, "项目 Q1 迁移到 Milvus"), hit => hit.Id == id);
    }

    [Fact]
    public async Task Update_Nonexistent_Throws()
    {
        var ex = await Assert.ThrowsAsync<UserFriendlyException>(
            () => _host.PublishAsync(new UpdateMemoryEntryCommand(999999, new UpdateMemoryEntryDto { Type = MemoryType.Fact, Content = "无此条目" })));
        Assert.Contains("记忆条目不存在", ex.Message);
    }

    [Fact]
    public async Task Delete_RemovesFromDetailAndIndex()
    {
        var agentId = await TestDataFactory.CreateAgentAsync(_host);
        var id = await CreateAsync(agentId, content: "待删除的记忆");

        await _host.PublishAsync(new DeleteMemoryEntryCommand(id));

        Assert.Null(await GetDetailAsync(id));
        Assert.DoesNotContain(await SearchIndexAsync(0, agentId, null, "待删除的记忆"), hit => hit.Id == id);
    }

    [Fact]
    public async Task Delete_Nonexistent_Throws()
    {
        var ex = await Assert.ThrowsAsync<UserFriendlyException>(() => _host.PublishAsync(new DeleteMemoryEntryCommand(999999)));
        Assert.Contains("记忆条目不存在", ex.Message);
    }

    [Fact]
    public async Task GetPagedList_FiltersByKeywordTypeAgentAndUser()
    {
        var suffix = Guid.NewGuid().ToString("N");
        var agentId = await TestDataFactory.CreateAgentAsync(_host, TestDataFactory.Agent(name: $"记忆筛选-{suffix}"));
        var otherAgentId = await TestDataFactory.CreateAgentAsync(_host);
        var byKeyword = await CreateAsync(agentId, MemoryType.Fact, $"关键字命中-{suffix}");
        var byType = await CreateAsync(agentId, MemoryType.Feedback, $"纠正-{suffix}");

        var userEntry = MemoryEntry.Create(42, agentId, MemoryType.Fact, $"用户条目-{suffix}", null);
        var sharedEntry = MemoryEntry.Create(null, otherAgentId, MemoryType.Fact, "其它 Agent 的共享条目", null);
        using (var scope = _host.CreateScope())
        {
            var repository = scope.ServiceProvider.GetRequiredService<IRepository<MemoryEntry, long>>();
            await repository.InsertAsync(userEntry);
            await repository.InsertAsync(sharedEntry);
        }

        var paged = await GetPagedAsync(new GetMemoryEntryPagedListRequestDto { Keyword = $"命中-{suffix}", Page = 1, PageSize = 10 });
        Assert.Equal(byKeyword, Assert.Single(paged.Items).Id);
        Assert.Equal($"记忆筛选-{suffix}", paged.Items[0].AgentName);

        paged = await GetPagedAsync(new GetMemoryEntryPagedListRequestDto { Type = MemoryType.Feedback, AgentId = agentId, Page = 1, PageSize = 10 });
        Assert.Equal(byType, Assert.Single(paged.Items).Id);

        paged = await GetPagedAsync(new GetMemoryEntryPagedListRequestDto { AgentId = agentId, UserId = 42, Page = 1, PageSize = 10 });
        Assert.Equal(userEntry.Id, Assert.Single(paged.Items).Id);

        paged = await GetPagedAsync(new GetMemoryEntryPagedListRequestDto { AgentId = otherAgentId, Page = 1, PageSize = 10 });
        Assert.Equal(sharedEntry.Id, Assert.Single(paged.Items).Id);

        var shared = await CreateAsync(agentId, MemoryType.Fact, "手动添加的共享条目");
        Assert.DoesNotContain((await GetPagedAsync(new GetMemoryEntryPagedListRequestDto { AgentId = agentId, UserId = 42, Page = 1, PageSize = 10 })).Items, x => x.Id == shared);
    }

    [Fact]
    public async Task DeleteAgent_RemovesItsEntriesAndIndex()
    {
        var agentId = await TestDataFactory.CreateAgentAsync(_host);
        var id = await CreateAsync(agentId, content: "随 Agent 一起删除的记忆");

        await _host.PublishAsync(new DeleteAgentCommand(agentId));

        Assert.Null(await GetDetailAsync(id));
        Assert.DoesNotContain(await SearchIndexAsync(0, agentId, null, "随 Agent 一起删除的记忆"), hit => hit.Id == id);
    }

    [Fact]
    public async Task Save_PersistsTenantNullableUserAndEnumColumn_AndSoftDeleteFilters()
    {
        var agentId = await TestDataFactory.CreateAgentAsync(_host);
        var id = await CreateAsync(agentId);

        // 新开 scope 查库，避免拿到同一 DbContext 里跟踪的旧实例
        using (var scope = _host.CreateScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<CikeOSDbContext>();
            var entry = await dbContext.MemoryEntries.AsNoTracking().SingleAsync(x => x.Id == id);
            Assert.Equal(0, entry.TenantId);
            Assert.True(entry.Id > 0);
            Assert.Null(entry.UserId);
            Assert.Equal(MemoryType.Fact, entry.Type);

            // 枚举落库是整数值列
            var rawType = await dbContext.Database.SqlQueryRaw<long>($"SELECT Type AS Value FROM MemoryEntries WHERE Id = {id}").SingleAsync();
            Assert.Equal((long)MemoryType.Fact, rawType);
        }

        await _host.PublishAsync(new DeleteMemoryEntryCommand(id));

        using (var scope = _host.CreateScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<CikeOSDbContext>();
            Assert.False(await dbContext.MemoryEntries.AnyAsync(x => x.Id == id));
        }
    }

    [Fact]
    public async Task Entries_AreIsolatedPerTenant()
    {
        var agentId = await TestDataFactory.CreateAgentAsync(_host);
        await WithTenantAsync(1, async () =>
        {
            var tenantAgent = await TestDataFactory.CreateAgentAsync(_host);
            await CreateAsync(tenantAgent, content: "租户一的记忆");
        });

        var paged = await GetPagedAsync(Paging());
        Assert.DoesNotContain(paged.Items, x => x.Content == "租户一的记忆");

        await WithTenantAsync(1, async () =>
        {
            var tenantPaged = await GetPagedAsync(Paging());
            Assert.Contains(tenantPaged.Items, x => x.Content == "租户一的记忆");
            Assert.DoesNotContain(tenantPaged.Items, x => x.AgentId == agentId);
        });
    }
}
