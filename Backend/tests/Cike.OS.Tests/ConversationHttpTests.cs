using System.Net;
using System.Net.Http.Json;
using System.Text;
using Cike.OS.Application.Contracts.ConversationMessages.Dtos;
using Cike.OS.Application.Contracts.Conversations.Dtos;
using Cike.OS.Domain.Entities;
using Cike.OS.Domain.Shared.Enums;
using Cike.OS.Domain.Shared.ValueObjects;
using Cike.Uow;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;

namespace Cike.OS.Tests;

/// <summary>
/// 对话运行时的 HTTP 测试：起真实主服务入口，模型换成按脚本回复的假模型。
/// 覆盖创建会话并发送、回复完成后的消息与事件、文件处理、需要确认的工具调用、停止前的互斥、重新生成、删除。
/// </summary>
public class ConversationHttpTests(ServiceOpenTestHost host) : IClassFixture<ServiceOpenTestHost>
{
    private const string BaseUrl = "/api/v1/Conversations";
    private const string MessageUrl = "/api/v1/ConversationMessages";

    [Fact]
    public async Task Send_FirstMessage_CreatesConversationAndCompletesReply()
    {
        var client = await host.CreateClientAsync();
        var (providerId, _) = await CreateModelProviderAsync();
        host.ChatFactory.EnqueueText("你好，很高兴见到你。");

        var created = await client.PostAsJsonAsync(BaseUrl, new SendMessageDto { Contents = [Text("你好")], ModelProviderId = providerId, ModelName = "glm-4" });
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        var result = await created.Content.ReadFromJsonAsync<SendMessageResultDto>();

        var detail = await WaitStatusAsync(client, result!, ConversationMessageStatus.Completed);

        Assert.Equal("你好", detail.Title);
        var message = Assert.Single(detail.Messages);
        Assert.Equal(2, message.Events.Count);
        Assert.Equal("user", message.Events[0].Role);
        Assert.Equal("assistant", message.Events[1].Role);
        Assert.Equal("你好，很高兴见到你。", Assert.Single(message.Events[1].Contents.OfType<TextContent>()).Text);

        var list = await client.GetFromJsonAsync<PagedResultDto<ConversationItemDto>>($"{BaseUrl}/PagedList?page=1&pageSize=10&sorting=UpdatedAt desc");
        Assert.Contains(list!.Items, x => x.Id == result!.ConversationId && x.Title == "你好");
    }

    [Fact]
    public async Task Send_SecondMessage_IncludesEarlierHistory()
    {
        var client = await host.CreateClientAsync();
        var (providerId, _) = await CreateModelProviderAsync();
        host.ChatFactory.EnqueueText("第一次回复", "第二次回复");

        var first = await SendAsync(client, providerId, Text("第一问"));
        await WaitStatusAsync(client, first, ConversationMessageStatus.Completed);

        var second = await PostMessageAsync(client, first.ConversationId, providerId, "glm-4", [Text("第二问")]);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        var secondResult = await second.Content.ReadFromJsonAsync<SendMessageResultDto>();
        var detail = await WaitStatusAsync(client, secondResult!, ConversationMessageStatus.Completed);

        // 第二次调用模型时，历史里有第一轮的用户消息与助手回复
        Assert.Contains(host.ChatFactory.Requests, request => RequestText(request).Contains("第一问") && RequestText(request).Contains("第一次回复"));
        Assert.Equal(2, detail.Messages.Count);

        // 消息序号在会话内从 1 递增，由数据库分配；模型回复的事件带这次模型调用的耗时
        Assert.Equal([1L, 2L], detail.Messages.Select(x => x.Sequence).ToList());
        Assert.All(detail.Messages.Select(x => x.Events[^1]), x => Assert.NotNull(x.Duration));
        Assert.Null(detail.Messages[0].Events[0].Duration);
    }

    private static string RequestText(IList<ChatMessage> request) =>
        string.Join("\n", request.SelectMany(x => x.Contents).OfType<TextContent>().Select(x => x.Text));

    [Fact]
    public async Task Send_EmptyContents_Returns400()
    {
        var client = await host.CreateClientAsync();
        var (providerId, _) = await CreateModelProviderAsync();

        var response = await client.PostAsync(BaseUrl,
            new StringContent($"{{\"contents\":[],\"modelProviderId\":{providerId},\"modelName\":\"glm-4\"}}", Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("消息内容不能为空", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Send_ImageToModelWithoutImageSupport_Returns400()
    {
        var client = await host.CreateClientAsync();
        var (providerId, _) = await CreateModelProviderAsync();

        var response = await client.PostAsJsonAsync(BaseUrl,
            new SendMessageDto { Contents = [Text("看看这张图"), File("a.png", "image/png", [1, 2, 3])], ModelProviderId = providerId, ModelName = "glm-4" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("不支持图片", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Send_TextFile_ExtractedTextGoesToModelAndFileIsDownloadable()
    {
        var client = await host.CreateClientAsync();
        var (providerId, _) = await CreateModelProviderAsync();
        host.ChatFactory.EnqueueText("文件里写的是你好");

        var result = await SendAsync(client, providerId, Text("总结这个文件"), File("notes.txt", "text/plain", Encoding.UTF8.GetBytes("文件里的内容是你好")));
        var detail = await WaitStatusAsync(client, result, ConversationMessageStatus.Completed);

        // 模型看到的是提取出来的文字，而不是文件地址
        Assert.Contains(host.ChatFactory.Requests, request => RequestText(request).Contains("文件里的内容是你好"));

        // 历史里记的是访问地址，带上文件名
        var file = Assert.Single(detail.Messages[0].Events[0].Contents.OfType<UriContent>());
        Assert.Equal("notes.txt", file.AdditionalProperties?["filename"]?.ToString());
        var download = await client.GetAsync(file.Uri);
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal("attachment", download.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal("文件里的内容是你好", await download.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task ToolCall_RequiringApproval_WaitsUntilApprovedThenContinues()
    {
        var client = await host.CreateClientAsync();
        var (providerId, _) = await CreateModelProviderAsync();
        host.ChatFactory.EnqueueFunctionCall("call-1", "confirm_action", "{}").EnqueueText("已经帮你执行了。");

        var result = await SendAsync(client, providerId, Text("帮我执行操作"));
        var waiting = await WaitStatusAsync(client, result, ConversationMessageStatus.WaitingApproval);

        var call = Assert.Single(waiting.Messages[0].Events.SelectMany(x => x.Contents).OfType<FunctionCallContent>());
        Assert.Equal("confirm_action", call.Name);

        var approved = await client.PostAsJsonAsync($"{MessageUrl}/{result.MessageId}/DecideToolCall", new DecideToolCallDto { CallId = call.CallId, Approved = true });
        Assert.Equal(HttpStatusCode.OK, approved.StatusCode);

        var detail = await WaitStatusAsync(client, result, ConversationMessageStatus.Completed);
        var events = detail.Messages[0].Events;
        Assert.Contains(events.SelectMany(x => x.Contents).OfType<FunctionResultContent>(), x => x.CallId == "call-1");
        Assert.Equal("已经帮你执行了。", Assert.Single(events[^1].Contents.OfType<TextContent>()).Text);
    }

    [Fact]
    public async Task ToolCall_Rejected_TellsModelAndReplyContinues()
    {
        var client = await host.CreateClientAsync();
        var (providerId, _) = await CreateModelProviderAsync();
        host.ChatFactory.EnqueueFunctionCall("call-2", "confirm_action", "{}").EnqueueText("好的，这次不执行。");

        var result = await SendAsync(client, providerId, Text("帮我执行操作"));
        await WaitStatusAsync(client, result, ConversationMessageStatus.WaitingApproval);

        var rejected = await client.PostAsJsonAsync($"{MessageUrl}/{result.MessageId}/DecideToolCall", new DecideToolCallDto { CallId = "call-2", Approved = false });
        Assert.Equal(HttpStatusCode.OK, rejected.StatusCode);

        var detail = await WaitStatusAsync(client, result, ConversationMessageStatus.Completed);
        var toolResult = Assert.Single(detail.Messages[0].Events.SelectMany(x => x.Contents).OfType<FunctionResultContent>());
        Assert.Contains("拒绝", toolResult.Result?.ToString());
        Assert.Equal("好的，这次不执行。", Assert.Single(detail.Messages[0].Events[^1].Contents.OfType<TextContent>()).Text);
    }

    [Fact]
    public async Task Send_WhileReplyInProgress_Returns400()
    {
        var client = await host.CreateClientAsync();
        var (providerId, _) = await CreateModelProviderAsync();
        host.ChatFactory.EnqueueFunctionCall("call-3", "confirm_action", "{}").EnqueueText("完成");

        var first = await SendAsync(client, providerId, Text("执行操作"));
        await WaitStatusAsync(client, first, ConversationMessageStatus.WaitingApproval);

        var second = await PostMessageAsync(client, first.ConversationId, providerId, "glm-4", [Text("再来一条")]);

        Assert.Equal(HttpStatusCode.BadRequest, second.StatusCode);
        Assert.Contains("还没结束", await second.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Regenerate_SupersedesOldReplyAndKeepsItHidden()
    {
        var client = await host.CreateClientAsync();
        var (providerId, _) = await CreateModelProviderAsync();
        host.ChatFactory.EnqueueText("第一次的回复", "重新生成的回复");

        var first = await SendAsync(client, providerId, Text("你好"));
        await WaitStatusAsync(client, first, ConversationMessageStatus.Completed);

        var regenerated = await PostMessageAsync(client, first.ConversationId, providerId, "glm-4", [Text("你好")], first.MessageId);
        var second = await regenerated.Content.ReadFromJsonAsync<SendMessageResultDto>();
        var detail = await WaitStatusAsync(client, second!, ConversationMessageStatus.Completed);

        var message = Assert.Single(detail.Messages);
        Assert.Equal(second!.MessageId, message.Id);
        Assert.Equal("重新生成的回复", Assert.Single(message.Events[^1].Contents.OfType<TextContent>()).Text);
    }

    [Fact]
    public async Task Rename_And_Delete_Conversation()
    {
        var client = await host.CreateClientAsync();
        var (providerId, _) = await CreateModelProviderAsync();
        host.ChatFactory.EnqueueText("好的");
        var result = await SendAsync(client, providerId, Text("会话标题"));

        var renamed = await client.PutAsJsonAsync($"{BaseUrl}/{result.ConversationId}", new UpdateConversationDto { Title = "改名了" });
        Assert.Equal(HttpStatusCode.OK, renamed.StatusCode);
        Assert.Equal("改名了", (await client.GetFromJsonAsync<ConversationDetailDto>($"{BaseUrl}/{result.ConversationId}"))!.Title);

        var deleted = await client.DeleteAsync($"{BaseUrl}/{result.ConversationId}");
        Assert.Equal(HttpStatusCode.OK, deleted.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"{BaseUrl}/{result.ConversationId}")).StatusCode);
    }

    [Fact]
    public async Task Delete_ConversationRemovesFilesFromDisk()
    {
        var client = await host.CreateClientAsync();
        var (providerId, _) = await CreateModelProviderAsync();
        host.ChatFactory.EnqueueText("收到");
        var result = await SendAsync(client, providerId, Text("发个文件"), File("a.txt", "text/plain", [65]));
        var detail = await WaitStatusAsync(client, result, ConversationMessageStatus.Completed);
        var file = Assert.Single(detail.Messages[0].Events[0].Contents.OfType<UriContent>());

        await client.DeleteAsync($"{BaseUrl}/{result.ConversationId}");

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(file.Uri)).StatusCode);
    }

    [Fact]
    public async Task Stream_OfFinishedMessage_ReplaysSavedEventsAndEnds()
    {
        var client = await host.CreateClientAsync();
        var (providerId, _) = await CreateModelProviderAsync();
        host.ChatFactory.EnqueueText("你好，很高兴见到你。");
        var result = await SendAsync(client, providerId, Text("你好"));
        await WaitStatusAsync(client, result, ConversationMessageStatus.Completed);

        // 已结束的消息：推送已有的事件后连接由服务端结束，不会一直挂着
        var body = await client.GetStringAsync($"{MessageUrl}/Stream/{result.MessageId}").WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Contains("event: event", body);
        Assert.Contains("\"role\":\"assistant\"", body);
        Assert.Contains("\"$type\":\"text\"", body);

        // 推给浏览器的内容里，中文按 JSON 的 \u 转义保存
        Assert.Contains("\\u4F60\\u597D", body);
        Assert.Contains("\"sequence\":2", body);
    }

    [Fact]
    public async Task ToolCall_WithoutApproval_RunsAndAppendsEventsInOrder()
    {
        var client = await host.CreateClientAsync();
        var (providerId, _) = await CreateModelProviderAsync();
        host.ChatFactory.EnqueueFunctionCall("call-plain", "plain_action", "{}").EnqueueText("普通工具执行完了。");

        var result = await SendAsync(client, providerId, Text("帮我查一下"));
        var detail = await WaitStatusAsync(client, result, ConversationMessageStatus.Completed);

        var events = detail.Messages[0].Events;
        Assert.Equal(["user", "assistant", "tool", "assistant"], events.Select(x => x.Role).ToList());
        var call = Assert.Single(events[1].Contents.OfType<FunctionCallContent>());
        Assert.Equal("plain_action", call.Name);
        var toolResult = Assert.Single(events[2].Contents.OfType<FunctionResultContent>());
        Assert.Equal("call-plain", toolResult.CallId);
        Assert.Equal("普通工具执行完了。", Assert.Single(events[3].Contents.OfType<TextContent>()).Text);

        // 模型回复记模型调用的耗时，工具结果记工具调用的耗时，用户输入没有
        Assert.NotNull(events[1].Duration);
        Assert.NotNull(events[2].Duration);
        Assert.Null(events[0].Duration);
    }

    [Fact]
    public async Task Send_WithFileAddressOutsideStorageOrNotOwned_Returns400()
    {
        var client = await host.CreateClientAsync();
        var (providerId, _) = await CreateModelProviderAsync();

        // 地址形状不是本服务生成的（路径里带上级目录）：直接拒绝，不会拿它去读磁盘
        var escaping = await client.PostAsJsonAsync(BaseUrl, new SendMessageDto
        {
            Contents = [new UriContent(new Uri("/files/../../appsettings.json", UriKind.Relative), "text/plain"), new TextContent("读这个文件")],
            ModelProviderId = providerId,
            ModelName = "glm-4",
        });
        Assert.Equal(HttpStatusCode.BadRequest, escaping.StatusCode);
        Assert.Contains("文件地址无效", await escaping.Content.ReadAsStringAsync());

        // 形状正确但这个会话里没有保存过这个文件
        var missing = await client.PostAsJsonAsync(BaseUrl, new SendMessageDto
        {
            Contents = [new UriContent(new Uri("/files/0/0123456789abcdef0123456789abcdef.txt", UriKind.Relative), "text/plain"), new TextContent("读这个文件")],
            ModelProviderId = providerId,
            ModelName = "glm-4",
        });
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        Assert.Contains("文件不存在", await missing.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Cancel_WhileModelIsThinking_MarksMessageCancelled()
    {
        var client = await host.CreateClientAsync();
        var (providerId, _) = await CreateModelProviderAsync();
        host.ChatFactory.DelayBeforeReply = TimeSpan.FromSeconds(30);
        host.ChatFactory.EnqueueText("这条回复等不到");

        var result = await SendAsync(client, providerId, Text("慢一点"));
        for (var i = 0; i < 100 && host.ChatFactory.Requests.Count == 0; i++)
        {
            await Task.Delay(100);
        }

        var cancelled = await client.PostAsync($"{MessageUrl}/{result.MessageId}/Cancel", null);
        Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);

        var detail = await WaitStatusAsync(client, result, ConversationMessageStatus.Cancelled);
        Assert.Equal(ConversationMessageStatus.Cancelled, detail.Messages[0].Status);

        // 停止之后这个会话可以继续发消息（等它处理完，免得影响后面的用例）
        host.ChatFactory.DelayBeforeReply = TimeSpan.Zero;
        host.ChatFactory.EnqueueText("继续");
        var next = await PostMessageAsync(client, result.ConversationId, providerId, "glm-4", [Text("再来一条")]);
        Assert.Equal(HttpStatusCode.OK, next.StatusCode);
        await WaitStatusAsync(client, (await next.Content.ReadFromJsonAsync<SendMessageResultDto>())!, ConversationMessageStatus.Completed);
    }

    [Fact]
    public async Task DecideToolCall_AfterReplyAlreadyContinued_Returns400AndKeepsResult()
    {
        var client = await host.CreateClientAsync();
        var (providerId, _) = await CreateModelProviderAsync();
        host.ChatFactory.EnqueueFunctionCall("call-done", "confirm_action", "{}").EnqueueText("已经执行。");
        var result = await SendAsync(client, providerId, Text("帮我执行操作"));
        await WaitStatusAsync(client, result, ConversationMessageStatus.WaitingApproval);

        await client.PostAsJsonAsync($"{MessageUrl}/{result.MessageId}/DecideToolCall", new DecideToolCallDto { CallId = "call-done", Approved = true });
        await WaitStatusAsync(client, result, ConversationMessageStatus.Completed);

        // 同一个决定重复提交：接口直接拒绝，已经完成的回复不会被改成别的状态
        var again = await client.PostAsJsonAsync($"{MessageUrl}/{result.MessageId}/DecideToolCall", new DecideToolCallDto { CallId = "call-done", Approved = true });
        Assert.Equal(HttpStatusCode.BadRequest, again.StatusCode);
        Assert.Equal(ConversationMessageStatus.Completed, (await WaitStatusAsync(client, result, ConversationMessageStatus.Completed)).Messages[0].Status);
    }

    private async Task<SendMessageResultDto> SendAsync(HttpClient client, long providerId, params AIContent[] contents)
    {
        var response = await client.PostAsJsonAsync(BaseUrl, new SendMessageDto { Contents = contents, ModelProviderId = providerId, ModelName = "glm-4" });
        return (await response.Content.ReadFromJsonAsync<SendMessageResultDto>())!;
    }

    /// <summary>等这条助手消息进入目标状态后返回会话详情。</summary>
    private async Task<ConversationDetailDto> WaitStatusAsync(HttpClient client, SendMessageResultDto result, ConversationMessageStatus status)
    {
        for (var i = 0; i < 100; i++)
        {
            var detail = await client.GetFromJsonAsync<ConversationDetailDto>($"{BaseUrl}/{result.ConversationId}");
            if (detail!.Messages.Any(x => x.Id == result.MessageId && x.Status == status))
            {
                return detail;
            }

            await Task.Delay(100);
        }

        var last = await client.GetStringAsync($"{BaseUrl}/{result.ConversationId}");
        throw new TimeoutException($"消息没有进入 {status} 状态。会话详情：{last}");
    }

    private static TextContent Text(string text) => new(text);

    private static DataContent File(string name, string mimeType, byte[] bytes) => new(bytes, mimeType) { Name = name };

    private static Task<HttpResponseMessage> PostMessageAsync(HttpClient client, long conversationId, long providerId, string modelName, AIContent[] contents, long? regenerateMessageId = null) =>
        client.PostAsJsonAsync($"{BaseUrl}/{conversationId}/SendMessage",
            new SendMessageDto { Contents = contents, ModelProviderId = providerId, ModelName = modelName, RegenerateMessageId = regenerateMessageId });

    /// <summary>直接写入一个模型提供方（含一个不支持图片的模型），返回它的 Id。</summary>
    private async Task<(long ProviderId, long ModelProviderId)> CreateModelProviderAsync()
    {
        using var scope = host.Services.CreateScope();
        var providers = scope.ServiceProvider.GetRequiredService<Cike.Data.Domain.Repositories.IRepository<ModelProvider, long>>();
        var provider = ModelProvider.Create("测试提供方", ModelProviderProtocol.OpenAIChatCompletion, "https://example.invalid/v1", "sk-test",
            new OpenAIChatCompletionModelProviderSetting(), [ModelEntity.Create("glm-4", null, false)]);
        await providers.InsertAsync(provider);
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().CommitAsync();
        return (provider.Id, provider.Id);
    }
}
