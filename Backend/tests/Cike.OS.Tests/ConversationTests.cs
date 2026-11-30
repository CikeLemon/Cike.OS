using Cike.OS.Application.Agents.Commands;
using Cike.OS.Application.Conversations;
using Cike.OS.Application.Conversations.Commands;
using Cike.OS.Application.Conversations.Queries;
using Cike.OS.Application.Contracts.Conversations.Dtos;
using Cike.OS.Application.Contracts.ModelProviders.Dtos;
using Cike.OS.Application.ModelProviders.Commands;
using Cike.OS.Domain.Shared.Enums;
using Cike.OS.Runtime;
using Cike.OS.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Cike.OS.Tests;

/// <summary>
/// 会话用例的业务规则：从发布 Command / Query 进入。流式枚举由端点负责，这里在 Run 创建后直接枚举事件流再发布 Finish 模拟端点。
/// 输入校验由 ConversationDtoValidatorTests / ConversationHttpTests 覆盖。
/// </summary>
public class ConversationTests : IClassFixture<CikeOSTestHost>
{
    private readonly CikeOSTestHost _host;

    public ConversationTests(CikeOSTestHost host)
    {
        _host = host;
    }

    private async Task<(long AgentId, long ProviderId, string ModelName)> SeedAsync()
    {
        var agentId = await TestDataFactory.CreateAgentAsync(_host, TestDataFactory.Agent($"对话助手-{Guid.NewGuid():N}", "回答问题"));
        var providerCommand = new Cike.OS.Application.ModelProviders.Commands.CreateModelProviderCommand(TestDataFactory.Provider(models: [TestDataFactory.Model("gpt-4o")]));
        await _host.PublishAsync(providerCommand);
        var providerId = providerCommand.Id;
        return (agentId, providerId, "gpt-4o");
    }

    private static SendConversationMessageDto Message(long providerId, string? text = "你好", List<long>? fileIds = null, ReasoningEffort? effort = null, string modelName = "gpt-4o") => new()
    {
        Text = text,
        FileIds = fileIds,
        ModelProviderId = providerId,
        ModelName = modelName,
        ReasoningEffort = effort,
    };

    /// <summary>模拟端点：枚举整条事件流，再按结果发布 Finish 落库。</summary>
    private async Task<List<TurnRunEvent>> DrainAndFinishAsync(AgentRun run, ConversationMessageStatus status = ConversationMessageStatus.Completed, string? error = null)
    {
        var events = new List<TurnRunEvent>();
        await foreach (var @event in run.Events)
        {
            events.Add(@event);
        }

        await _host.PublishAsync(new FinishConversationTurnCommand(run.TurnId, status, error, run.State.ResponseMessages, run.State.ToolDurations, run.State.Summary));
        return events;
    }

    private async Task<List<ConversationMessageItemDto>> MessagesAsync(long conversationId, long? before = null, int pageSize = 20)
    {
        var query = new GetConversationMessagesQuery(conversationId, before, pageSize);
        await _host.PublishAsync(query);
        return query.Result!;
    }

    [Fact]
    public async Task Create_GeneratesTitleFromText_PersistsUserAndAssistantEvents()
    {
        var (agentId, providerId, _) = await SeedAsync();

        var command = new CreateConversationDto
        {
            AgentId = agentId,
            Text = "这是一个非常非常长的首条消息，用来验证标题只会截取前三十个字",
            ModelProviderId = providerId,
            ModelName = "gpt-4o",
            ReasoningEffort = ReasoningEffort.High,
        };
        var create = new CreateConversationCommand(command);
        await _host.PublishAsync(create);
        Assert.True(create.ConversationId > 0);
        Assert.Equal(command.Text[..30], create.Title);
        var events = await DrainAndFinishAsync(create.Run!);

        Assert.Contains(events, x => x is TurnRunEvent.Text);
        var turn = Assert.Single(await MessagesAsync(create.ConversationId));
        Assert.Equal(ConversationMessageStatus.Completed, turn.Status);
        Assert.Equal(1, turn.Sequence);
        Assert.Equal("gpt-4o", turn.ModelName);
        Assert.Equal(ReasoningEffort.High, turn.ReasoningEffort);
        // 用户消息 + 助手回复
        Assert.Equal([ChatRole.User, ChatRole.Assistant], turn.Events.Select(x => x.Role).ToList());
        Assert.Equal(command.Text, Assert.IsType<TextContent>(turn.Events[0].Contents[0]).Text);
        // 流式按帧落成多个 TextContent：拼接后断言
        Assert.StartsWith("回复：", string.Concat(turn.Events[1].Contents.OfType<TextContent>().Select(x => x.Text)));
    }

    [Fact]
    public async Task Create_WithOnlyFile_UsesFileNameAsTitle_AndAttachFile()
    {
        var (agentId, providerId, _) = await SeedAsync();
        var upload = new UploadConversationFileCommand(new MemoryStream("hello"u8.ToArray()), "report.txt", "text/plain");
        await _host.PublishAsync(upload);
        var fileId = upload.Result!.FileId;

        var create = new CreateConversationDto { AgentId = agentId, FileIds = [fileId], ModelProviderId = providerId, ModelName = "gpt-4o" };
        var command = new CreateConversationCommand(create);
        await _host.PublishAsync(command);
        await DrainAndFinishAsync(command.Run!);

        Assert.Equal("report.txt", command.Title);
        var turn = Assert.Single(await MessagesAsync(command.ConversationId));
        var userEvent = turn.Events[0];
        // 文件引用（UriContent）+ 文档正文（txt 可提取）
        Assert.Contains(userEvent.Contents, x => x is UriContent);
        Assert.Contains(userEvent.Contents.OfType<TextContent>(), x => x.Text.Contains("hello"));
        var file = Assert.Single(userEvent.Files);
        Assert.Equal(fileId, file.FileId);
    }

    [Fact]
    public async Task Send_RejectsUnknownConversation_DeletedAgent_UnknownModel_OtherUsersFile()
    {
        var (agentId, providerId, _) = await SeedAsync();

        var unknownConversation = new SendMessageCommand(999999, Message(providerId));
        var ex1 = await Assert.ThrowsAsync<UserFriendlyException>(() => _host.PublishAsync(unknownConversation));
        Assert.Contains("会话不存在", ex1.Message);

        var create = new CreateConversationCommand(new CreateConversationDto { AgentId = agentId, Text = "hi", ModelProviderId = providerId, ModelName = "gpt-4o" });
        await _host.PublishAsync(create);
        await DrainAndFinishAsync(create.Run!);

        var ex3 = await Assert.ThrowsAsync<UserFriendlyException>(() => _host.PublishAsync(new SendMessageCommand(create.ConversationId, Message(providerId, modelName: "nope"))));
        Assert.Contains("不存在该模型", ex3.Message);

        await _host.PublishAsync(new DeleteAgentCommand(agentId));
        var ex2 = await Assert.ThrowsAsync<UserFriendlyException>(() => _host.PublishAsync(new SendMessageCommand(create.ConversationId, Message(providerId))));
        Assert.Contains("Agent 已删除", ex2.Message);

        var upload = new UploadConversationFileCommand(new MemoryStream([1]), "a.bin", "application/octet-stream");
        await _host.PublishAsync(upload);
        var freshAgentId = await TestDataFactory.CreateAgentAsync(_host, TestDataFactory.Agent());
        using (var scope = _host.CreateScope())
        {
            scope.ServiceProvider.GetRequiredService<FakeCurrentUser>().Id = "someone-else";
            var ex4 = await Assert.ThrowsAsync<UserFriendlyException>(() => _host.PublishAsync(new CreateConversationCommand(new CreateConversationDto { AgentId = freshAgentId, FileIds = [upload.Result!.FileId], ModelProviderId = providerId, ModelName = "gpt-4o" })));
            Assert.Contains("不属于当前用户", ex4.Message);
            scope.ServiceProvider.GetRequiredService<FakeCurrentUser>().Id = "test-user";
        }
    }

    [Fact]
    public async Task Regenerate_ReusesTurn_KeepsModelSnapshot_AndRequiresLastTurn()
    {
        var (agentId, providerId, _) = await SeedAsync();
        var create = new CreateConversationCommand(new CreateConversationDto { AgentId = agentId, Text = "第一问", ModelProviderId = providerId, ModelName = "gpt-4o", ReasoningEffort = ReasoningEffort.Medium });
        await _host.PublishAsync(create);
        await DrainAndFinishAsync(create.Run!);
        var second = new SendMessageCommand(create.ConversationId, Message(providerId, "第二问", effort: ReasoningEffort.Medium));
        await _host.PublishAsync(second);
        await DrainAndFinishAsync(second.Run!);

        // 中间轮次不能重新生成
        var ex = await Assert.ThrowsAsync<UserFriendlyException>(() => _host.PublishAsync(new RegenerateConversationMessageCommand(create.ConversationId, create.TurnId)));
        Assert.Contains("最后一个轮次", ex.Message);
        var ex2 = await Assert.ThrowsAsync<UserFriendlyException>(() => _host.PublishAsync(new RegenerateConversationMessageCommand(second.ConversationId, 999999)));
        Assert.Contains("轮次不存在", ex2.Message);

        var regenerate = new RegenerateConversationMessageCommand(create.ConversationId, second.TurnId);
        await _host.PublishAsync(regenerate);
        Assert.Equal(second.TurnId, regenerate.Run!.TurnId);
        await DrainAndFinishAsync(regenerate.Run);

        var turns = await MessagesAsync(create.ConversationId);
        Assert.Equal(2, turns.Count);
        var regenerated = turns[1];
        Assert.Equal(ConversationMessageStatus.Completed, regenerated.Status);
        // 重新生成只留用户消息再重新产生回复，不会重复用户消息
        Assert.Equal([ChatRole.User, ChatRole.Assistant], regenerated.Events.Select(x => x.Role).ToList());
        Assert.Equal(ReasoningEffort.Medium, regenerated.ReasoningEffort);
    }

    [Fact]
    public async Task Finish_MarksFailedAndCancelled_AndAdvancesSummary()
    {
        var (agentId, providerId, _) = await SeedAsync();
        var create = new CreateConversationDto { AgentId = agentId, Text = "会失败的", ModelProviderId = providerId, ModelName = "gpt-4o" };
        var command = new CreateConversationCommand(create);
        await _host.PublishAsync(command);
        await DrainAndFinishAsync(command.Run!, ConversationMessageStatus.Failed, "模型调用失败：boom");
        var failed = Assert.Single(await MessagesAsync(command.ConversationId));
        Assert.Equal(ConversationMessageStatus.Failed, failed.Status);
        Assert.Equal("模型调用失败：boom", failed.ErrorMessage);

        var second = new SendMessageCommand(command.ConversationId, Message(providerId, "会停止的"));
        await _host.PublishAsync(second);
        await DrainAndFinishAsync(second.Run!, ConversationMessageStatus.Cancelled);
        Assert.Equal(ConversationMessageStatus.Cancelled, (await MessagesAsync(command.ConversationId))[1].Status);

        // 摘要随一轮结束推进（这里用第三轮，带摘要的 Finish）
        var third = new SendMessageCommand(command.ConversationId, Message(providerId, "第三轮"));
        await _host.PublishAsync(third);
        await _host.PublishAsync(new FinishConversationTurnCommand(third.TurnId, ConversationMessageStatus.Completed, null, [], new Dictionary<string, int>(), new SummaryUpdate("摘要内容", 2)));
        using var scope = _host.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<Cike.OS.EntityFrameworkCore.CikeOSDbContext>();
        var conversation = await dbContext.Conversations.AsNoTracking().SingleAsync(x => x.Id == command.ConversationId);
        Assert.Equal(("摘要内容", 2L), (conversation.Summary, conversation.SummaryUpToSequence));
    }

    [Fact]
    public async Task Rename_And_Delete_RemovesEverything()
    {
        var (agentId, providerId, _) = await SeedAsync();
        var create = new CreateConversationDto { AgentId = agentId, Text = "待删除", ModelProviderId = providerId, ModelName = "gpt-4o" };
        var command = new CreateConversationCommand(create);
        await _host.PublishAsync(command);
        await DrainAndFinishAsync(command.Run!);

        await _host.PublishAsync(new UpdateConversationCommand(command.ConversationId, new UpdateConversationDto { Title = "新标题" }));
        var list = new GetConversationPagedListQuery(new Cike.Contracts.EntityDtos.PagedAndSortedResultRequest { Page = 1, PageSize = 50 });
        await _host.PublishAsync(list);
        var item = Assert.Single(list.Result!.Items.Where(x => x.Id == command.ConversationId));
        Assert.Equal("新标题", item.Title);
        Assert.NotEqual(ConversationCommandHandler.DeletedAgentName, item.AgentName);

        await _host.PublishAsync(new DeleteConversationCommand(command.ConversationId));
        var messages = new GetConversationMessagesQuery(command.ConversationId, null, 20);
        await _host.PublishAsync(messages);
        Assert.Null(messages.Result);
        list = new GetConversationPagedListQuery(new Cike.Contracts.EntityDtos.PagedAndSortedResultRequest { Page = 1, PageSize = 50 });
        await _host.PublishAsync(list);
        Assert.DoesNotContain(list.Result!.Items, x => x.Id == command.ConversationId);
    }

    [Fact]
    public async Task GetMessages_PagesUpwardBySequence()
    {
        var (agentId, providerId, _) = await SeedAsync();
        var create = new CreateConversationDto { AgentId = agentId, Text = "一", ModelProviderId = providerId, ModelName = "gpt-4o" };
        var command = new CreateConversationCommand(create);
        await _host.PublishAsync(command);
        await DrainAndFinishAsync(command.Run!);
        foreach (var text in new[] { "二", "三" })
        {
            var send = new SendMessageCommand(command.ConversationId, Message(providerId, text));
            await _host.PublishAsync(send);
            await DrainAndFinishAsync(send.Run!);
        }

        var all = await MessagesAsync(command.ConversationId);
        Assert.Equal([1L, 2L, 3L], all.Select(x => x.Sequence).ToList());
        var earlier = await MessagesAsync(command.ConversationId, before: 3, pageSize: 1);
        Assert.Equal([2L], earlier.Select(x => x.Sequence).ToList());
    }
}
