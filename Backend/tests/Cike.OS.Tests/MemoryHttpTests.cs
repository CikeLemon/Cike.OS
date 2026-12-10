using System.Net;
using System.Net.Http.Json;
using Cike.OS.Application.Contracts.Conversations.Dtos;
using Cike.OS.Application.Contracts.Memories.Dtos;
using Cike.OS.Application.Contracts.ModelProviders.Dtos;
using Cike.OS.Domain.Shared.Enums;
using Cike.OS.Domain.Shared.ValueObjects;
using Cike.Uow;
using Microsoft.Extensions.AI;

namespace Cike.OS.Tests;

/// <summary>记忆条目的 HTTP 测试：管理接口的增改删查与请求校验，以及一轮对话结束后的自动抽取。</summary>
public class MemoryHttpTests(ServiceOpenTestHost host) : IClassFixture<ServiceOpenTestHost>
{
    private const string BaseUrl = "/api/v1/Memories";

    [Fact]
    public async Task List_Update_Delete_RoundTrip()
    {
        var client = await host.CreateClientAsync();
        var entry = await CreateEntryAsync("回复用中文", MemoryType.Feedback);

        var list = await client.GetFromJsonAsync<PagedResultDto<MemoryEntryItemDto>>($"{BaseUrl}/PagedList?page=1&pageSize=10&sorting=UpdatedAt desc&type={MemoryType.Feedback}&keyword=中文");
        Assert.Contains(list!.Items, x => x.Content == "回复用中文");

        var updated = await client.PutAsJsonAsync($"{BaseUrl}/{entry.Id}", new UpdateMemoryEntryDto { Type = MemoryType.User, Content = "回复用中文，尽量简短", IsPinned = true });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);

        list = await client.GetFromJsonAsync<PagedResultDto<MemoryEntryItemDto>>($"{BaseUrl}/PagedList?page=1&pageSize=10&sorting=UpdatedAt desc&keyword=简短");
        var item = Assert.Single(list!.Items, x => x.Id == entry.Id);
        Assert.Equal(MemoryType.User, item.Type);
        Assert.True(item.IsPinned);

        Assert.Equal(HttpStatusCode.OK, (await client.DeleteAsync($"{BaseUrl}/{entry.Id}")).StatusCode);
        list = await client.GetFromJsonAsync<PagedResultDto<MemoryEntryItemDto>>($"{BaseUrl}/PagedList?page=1&pageSize=10&sorting=UpdatedAt desc");
        Assert.DoesNotContain(list!.Items, x => x.Id == entry.Id);
    }

    [Fact]
    public async Task Update_EmptyContent_Returns400()
    {
        var client = await host.CreateClientAsync();
        var entry = await CreateEntryAsync("一条记忆", MemoryType.Project);

        var response = await client.PutAsJsonAsync($"{BaseUrl}/{entry.Id}", new UpdateMemoryEntryDto { Type = MemoryType.Project, Content = "" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("内容不能为空", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task CompletedReply_ExtractsMemory_AndNextConversationSeesIt()
    {
        var client = await host.CreateClientAsync();
        host.ChatFactory.ExtractionResponse = """[{"action":"add","id":null,"type":"user","content":"用户是后端开发，主要写 .NET","importance":8}]""";
        host.ChatFactory.EnqueueText("记住了", "好的");

        var providerId = await CreateModelProviderAsync(client);
        var first = await SendAsync(client, providerId, "我是后端开发，主要写 .NET");
        await WaitCompletedAsync(client, first.ConversationId);

        var list = await WaitForMemoryAsync(client, ".NET");
        var extracted = Assert.Single(list!.Items, x => x.Content == "用户是后端开发，主要写 .NET");
        Assert.Equal(MemoryType.User, extracted.Type);

        // 下一个会话里，记忆块进入了模型的上下文
        var second = await SendAsync(client, providerId, "帮我看看这段代码");
        await WaitCompletedAsync(client, second.ConversationId);
        Assert.Contains(host.ChatFactory.Requests, request => RequestText(request).Contains("帮我看看这段代码") && RequestText(request).Contains("用户是后端开发，主要写 .NET"));
    }

    [Fact]
    public async Task CompletedReply_SecretsAreNotRemembered()
    {
        var client = await host.CreateClientAsync();
        host.ChatFactory.ExtractionResponse = """[{"action":"add","id":null,"type":"reference","content":"我的 api_key=sk-abcdefghijklmnopqrstuvwxyz","importance":5}]""";
        host.ChatFactory.EnqueueText("好的");

        var providerId = await CreateModelProviderAsync(client);
        var result = await SendAsync(client, providerId, "我的密钥是 api_key=sk-abcdefghijklmnopqrstuvwxyz");
        await WaitCompletedAsync(client, result.ConversationId);
        await WaitForExtractionAsync();

        var list = await client.GetFromJsonAsync<PagedResultDto<MemoryEntryItemDto>>($"{BaseUrl}/PagedList?page=1&pageSize=10&sorting=UpdatedAt desc");
        Assert.DoesNotContain(list!.Items, x => x.Content.Contains("sk-abcdefghijklmnopqrstuvwxyz"));
    }

    private static string RequestText(IList<ChatMessage> request) =>
        string.Join("\n", request.SelectMany(x => x.Contents).OfType<TextContent>().Select(x => x.Text));

    /// <summary>抽取在回复完成后的后台进行：等到模型收到抽取请求为止。</summary>
    private async Task WaitForExtractionAsync()
    {
        for (var i = 0; i < 100 && !host.ChatFactory.Requests.Any(x => RequestText(x).Contains("你负责维护一个助手对用户的长期记忆")); i++)
        {
            await Task.Delay(100);
        }
    }

    /// <summary>抽取在回复完成后的后台进行：等到包含关键字的记忆出现后返回列表。</summary>
    private async Task<PagedResultDto<MemoryEntryItemDto>> WaitForMemoryAsync(HttpClient client, string keyword)
    {
        for (var i = 0; i < 100; i++)
        {
            var list = await client.GetFromJsonAsync<PagedResultDto<MemoryEntryItemDto>>($"{BaseUrl}/PagedList?page=1&pageSize=10&sorting=UpdatedAt desc&keyword={Uri.EscapeDataString(keyword)}");
            if (list!.Items.Count > 0)
            {
                return list;
            }

            await Task.Delay(100);
        }

        throw new TimeoutException($"没有抽出包含「{keyword}」的记忆。");
    }

    private async Task<MemoryEntryItemDto> CreateEntryAsync(string content, MemoryType type)
    {
        using var scope = host.Services.CreateScope();
        var entries = scope.ServiceProvider.GetRequiredService<Cike.Data.Domain.Repositories.IRepository<Cike.OS.Domain.Entities.MemoryEntry, long>>();
        var entry = Cike.OS.Domain.Entities.MemoryEntry.Create(Cike.OS.Service.Open.DevelopmentCurrentUser.UserId, type, content, 5, 1);
        await entries.InsertAsync(entry);
        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().CommitAsync();
        return new MemoryEntryItemDto { Id = entry.Id, Content = entry.Content };
    }

    /// <summary>走 HTTP 接口创建模型提供方（含一个不支持图片的模型 glm-4）：创建接口会把模型写进缓存，发消息时校验才过得了。</summary>
    private static async Task<long> CreateModelProviderAsync(HttpClient client)
    {
        var created = await client.PostAsJsonAsync("/api/v1/ModelProviders", new CreateModelProviderDto
        {
            Name = $"记忆测试提供方-{Guid.NewGuid():N}",
            Protocol = ModelProviderProtocol.OpenAIChatCompletion,
            BaseUrl = "https://example.invalid/v1",
            ApiKey = "sk-test",
            Setting = new OpenAIChatCompletionModelProviderSetting(),
            Models = [new ModelItemDto { Name = "glm-4" }],
        });
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        return long.Parse((await created.Content.ReadFromJsonAsync<string>())!);
    }

    private static async Task<SendMessageResultDto> SendAsync(HttpClient client, long providerId, string text)
    {
        var response = await client.PostAsJsonAsync("/api/v1/Conversations",
            new SendMessageDto { Contents = [new TextContent(text)], ModelProviderId = providerId, ModelName = "glm-4" });
        return (await response.Content.ReadFromJsonAsync<SendMessageResultDto>())!;
    }

    private static async Task WaitCompletedAsync(HttpClient client, long conversationId)
    {
        for (var i = 0; i < 100; i++)
        {
            var detail = await client.GetFromJsonAsync<ConversationDetailDto>($"/api/v1/Conversations/{conversationId}");
            if (detail!.Messages.Count > 0 && detail.Messages[^1].Status == ConversationMessageStatus.Completed)
            {
                return;
            }

            await Task.Delay(100);
        }

        throw new TimeoutException("回复没有完成。");
    }
}
