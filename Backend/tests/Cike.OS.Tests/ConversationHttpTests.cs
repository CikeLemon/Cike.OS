using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Cike.Contracts.EntityDtos;
using Cike.OS.Application.Agents.Commands;
using Cike.OS.Application.Contracts.Conversations.Dtos;
using Cike.OS.Application.ModelProviders.Commands;
using Cike.OS.Domain.Shared.Enums;
using Cike.OS.Tests.Infrastructure;
using Xunit;

namespace Cike.OS.Tests;

/// <summary>
/// 会话 HTTP 形状（真实主服务入口 + SQLite 内存库 + 假模型客户端）：三条 SSE 的 Content-Type 与首帧、校验 400 + ProblemDetails、
/// 业务拒绝 400 + 消息文本、404、文件上传 multipart 与按 Id 读回、重命名 / 删除 / 分页 / 翻页路由。
/// </summary>
public class ConversationHttpTests : IClassFixture<ServiceOpenTestHost>
{
    private readonly ServiceOpenTestHost _host;

    public ConversationHttpTests(ServiceOpenTestHost host)
    {
        _host = host;
    }

    private async Task<long> CreateAgentAsync(string name)
    {
        var command = new CreateAgentCommand(TestDataFactory.Agent(name));
        await _host.PublishAsync(command);
        return command.Id;
    }

    private async Task<long> CreateProviderAsync()
    {
        var command = new CreateModelProviderCommand(TestDataFactory.Provider(models: [TestDataFactory.Model("gpt-4o")]));
        await _host.PublishAsync(command);
        return command.Id;
    }

    private static StringContent Json<T>(T body) => new(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");

    /// <summary>SSE 请求：读到响应头就返回，正文由调用方整体读出（测试里模型客户端是瞬时的）。</summary>
    private static async Task<HttpResponseMessage> PostSseAsync(HttpClient client, string url, HttpContent? content)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = content };
        return await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
    }

    private async Task<(string Title, long MessageId, string Body)> CreateConversationAsync(HttpClient client, long agentId, long providerId, string text)
    {
        using var response = await PostSseAsync(client, "/api/v1/Conversations", Json(new CreateConversationDto
        {
            AgentId = agentId,
            Text = text,
            ModelProviderId = providerId,
            ModelName = "gpt-4o",
        }));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/event-stream", response.Content.Headers.ContentType!.MediaType);
        var body = await response.Content.ReadAsStringAsync();
        var started = body.Split('\n').First(x => x.StartsWith("data:") && x.Contains("conversationId"));
        using var doc = JsonDocument.Parse(started[5..].Trim());
        return (doc.RootElement.GetProperty("title").GetString()!, long.Parse(doc.RootElement.GetProperty("messageId").GetString()!), body);
    }

    private async Task<long> FindConversationIdAsync(HttpClient client, string title)
    {
        var list = await client.GetFromJsonAsync<PagedResultDto<ConversationItemDto>>("/api/v1/Conversations/PagedList?Page=1&PageSize=50&Sorting=UpdatedAt%20desc");
        return list!.Items.First(x => x.Title == title).Id;
    }

    [Fact]
    public async Task Create_StreamsSse_ThenMessages_Put_Delete_Work()
    {
        var client = _host.CreateClient();
        var agentId = await CreateAgentAsync("HTTP 助手");
        var providerId = await CreateProviderAsync();

        var (title, messageId, body) = await CreateConversationAsync(client, agentId, providerId, "HTTP 首条消息");
        Assert.Equal("HTTP 首条消息", title);
        Assert.Contains("event: text", body);
        Assert.Contains("event: done", body);
        Assert.Contains("\"delta\":\"回复", body);

        var conversationId = await FindConversationIdAsync(client, "HTTP 首条消息");
        var list = await client.GetFromJsonAsync<PagedResultDto<ConversationItemDto>>("/api/v1/Conversations/PagedList?Page=1&PageSize=50&Sorting=UpdatedAt%20desc");
        Assert.Equal(agentId, list!.Items.First(x => x.Id == conversationId).AgentId);

        var history = await client.GetFromJsonAsync<List<ConversationMessageItemDto>>($"/api/v1/Conversations/{conversationId}/Messages");
        var turn = Assert.Single(history!);
        Assert.Equal(ConversationMessageStatus.Completed, turn.Status);
        Assert.Equal(2, turn.Events.Count);
        Assert.Equal(messageId, turn.Id);

        using var put = await client.PutAsync($"/api/v1/Conversations/{conversationId}", Json(new UpdateConversationDto { Title = "改名了" }));
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
        using var unknown = await client.PutAsync("/api/v1/Conversations/999999", Json(new UpdateConversationDto { Title = "x" }));
        Assert.Equal(HttpStatusCode.BadRequest, unknown.StatusCode);

        using var delete = await client.DeleteAsync($"/api/v1/Conversations/{conversationId}");
        Assert.Equal(HttpStatusCode.OK, delete.StatusCode);
        using var gone = await client.GetAsync($"/api/v1/Conversations/{conversationId}/Messages");
        Assert.Equal(HttpStatusCode.NotFound, gone.StatusCode);
    }

    [Fact]
    public async Task Send_Regenerate_Routes_Work()
    {
        var client = _host.CreateClient();
        var agentId = await CreateAgentAsync("SSE 助手");
        var providerId = await CreateProviderAsync();
        await CreateConversationAsync(client, agentId, providerId, "SSE 首条");
        var conversationId = await FindConversationIdAsync(client, "SSE 首条");

        using (var send = await PostSseAsync(client, $"/api/v1/Conversations/{conversationId}/Messages", Json(new SendConversationMessageDto
        {
            Text = "第二条",
            ModelProviderId = providerId,
            ModelName = "gpt-4o",
        })))
        {
            Assert.Equal("text/event-stream", send.Content.Headers.ContentType!.MediaType);
            Assert.Contains("event: done", await send.Content.ReadAsStringAsync());
        }

        var history = await client.GetFromJsonAsync<List<ConversationMessageItemDto>>($"/api/v1/Conversations/{conversationId}/Messages");
        Assert.Equal(2, history!.Count);

        using (var regenerate = await PostSseAsync(client, $"/api/v1/Conversations/{conversationId}/Messages/{history[0].Id}/Regenerate", null))
        {
            Assert.Equal(HttpStatusCode.BadRequest, regenerate.StatusCode);
        }

        using (var regenerateLast = await PostSseAsync(client, $"/api/v1/Conversations/{conversationId}/Messages/{history[1].Id}/Regenerate", null))
        {
            Assert.Equal("text/event-stream", regenerateLast.Content.Headers.ContentType!.MediaType);
        }

        using var missing = await PostSseAsync(client, "/api/v1/Conversations/999999/Messages", Json(new SendConversationMessageDto { Text = "x", ModelProviderId = providerId, ModelName = "gpt-4o" }));
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
    }

    [Fact]
    public async Task Validation_Errors_AreProblemDetails()
    {
        var client = _host.CreateClient();

        using var empty = await PostSseAsync(client, "/api/v1/Conversations", Json(new CreateConversationDto()));
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        Assert.Equal("application/problem+json", empty.Content.Headers.ContentType!.MediaType);

        using var rename = await client.PutAsync("/api/v1/Conversations/1", Json(new UpdateConversationDto { Title = "" }));
        Assert.Equal(HttpStatusCode.BadRequest, rename.StatusCode);
    }

    [Fact]
    public async Task Upload_And_Download_File_RoundTrip()
    {
        var client = _host.CreateClient();
        using var content = new MultipartFormDataContent();
        content.Add(new ByteArrayContent("file body"u8.ToArray()), "file", "notes.txt");
        using var upload = await client.PostAsync("/api/v1/Conversations/Files/Upload", content);
        Assert.Equal(HttpStatusCode.OK, upload.StatusCode);
        var result = await upload.Content.ReadFromJsonAsync<ConversationFileUploadResultDto>();
        Assert.Equal("notes.txt", result!.Name);
        Assert.Equal(9, result.Size);

        using var download = await client.GetAsync($"/api/v1/Conversations/Files/{result.FileId}");
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal("file body", await download.Content.ReadAsStringAsync());

        _host.SetCurrentUserId("another-user");
        try
        {
            using var forbidden = await client.GetAsync($"/api/v1/Conversations/Files/{result.FileId}");
            Assert.Equal(HttpStatusCode.NotFound, forbidden.StatusCode);
        }
        finally
        {
            _host.SetCurrentUserId(null);
        }
    }
}
