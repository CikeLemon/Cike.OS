using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Cike.OS.Application.Agents.Commands;
using Cike.OS.Application.Contracts.Agents.Dtos;
using Cike.OS.Tests.Infrastructure;
using Xunit;

namespace Cike.OS.Tests;

/// <summary>
/// 记忆条目五条约定路由的 HTTP 形状：动词、路径（EF 复数服务 → MemoryEntries）、校验与业务拒绝两种 400、详情的 404、Id 以字符串回传。
/// 业务规则由 MemoryEntryTests 经命令 / 查询接缝覆盖，这里不重复。
/// </summary>
public class MemoryEntryHttpTests : IClassFixture<ServiceOpenTestHost>
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private readonly ServiceOpenTestHost _host;

    public MemoryEntryHttpTests(ServiceOpenTestHost host)
    {
        _host = host;
    }

    private static StringContent Json(object body) => new(JsonSerializer.Serialize(body, Web), Encoding.UTF8, "application/json");

    private static object Body(long agentId, int type, string content) => new { agentId, type, content };

    private static async Task<long> ReadIdAsync(HttpResponseMessage response)
    {
        response.EnsureSuccessStatusCode();
        return long.Parse(JsonSerializer.Deserialize<string>(await response.Content.ReadAsStringAsync(), Web)!);
    }

    private static async Task<string> ReadMessageAsync(HttpResponseMessage response) =>
        JsonSerializer.Deserialize<string>(await response.Content.ReadAsStringAsync(), Web)!;

    private async Task<long> CreateAgentAsync()
    {
        var command = new CreateAgentCommand(TestDataFactory.Agent());
        await _host.PublishAsync(command);
        return command.Id;
    }

    [Fact]
    public async Task GetDetail_OfUnknownEntry_Returns404()
    {
        using var http = _host.CreateClient();

        Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync("/api/v1/MemoryEntries/999999")).StatusCode);
    }

    [Fact]
    public async Task Post_ThenGetDetailAndPagedList_Put_Delete()
    {
        using var http = _host.CreateClient();
        var agentId = await CreateAgentAsync();
        var content = $"http-{Guid.NewGuid():N}";

        // Ok<long> 的响应体是带引号的 JSON 字符串
        var id = await ReadIdAsync(await http.PostAsync("/api/v1/MemoryEntries", Json(Body(agentId, 3, content))));
        Assert.True(id > 0);

        var detail = await http.GetFromJsonAsync<JsonElement>($"/api/v1/MemoryEntries/{id}");
        Assert.Equal(id.ToString(), detail.GetProperty("id").GetString());
        Assert.Equal(content, detail.GetProperty("content").GetString());
        Assert.Equal(3, detail.GetProperty("type").GetInt32());
        Assert.Equal(agentId.ToString(), detail.GetProperty("agentId").GetString());
        Assert.Equal(JsonValueKind.Null, detail.GetProperty("userId").ValueKind);

        var paged = await http.GetFromJsonAsync<JsonElement>($"/api/v1/MemoryEntries/PagedList?agentId={agentId}&Page=1&PageSize=10&Sorting=UpdatedAt%20desc");
        var row = Assert.Single(paged.GetProperty("items").EnumerateArray());
        Assert.Equal(id.ToString(), row.GetProperty("id").GetString());

        var updated = await http.PutAsync($"/api/v1/MemoryEntries/{id}", Json(new { type = 2, content = "改过了" }));
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        Assert.Equal("改过了", (await http.GetFromJsonAsync<JsonElement>($"/api/v1/MemoryEntries/{id}")).GetProperty("content").GetString());

        Assert.Equal(HttpStatusCode.OK, (await http.DeleteAsync($"/api/v1/MemoryEntries/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync($"/api/v1/MemoryEntries/{id}")).StatusCode);

        var again = await http.DeleteAsync($"/api/v1/MemoryEntries/{id}");
        Assert.Equal(HttpStatusCode.BadRequest, again.StatusCode);
        Assert.Equal("记忆条目不存在。", await ReadMessageAsync(again));
    }

    [Fact]
    public async Task Post_InvalidBody_ReturnsProblemDetails400()
    {
        using var http = _host.CreateClient();

        var response = await http.PostAsync("/api/v1/MemoryEntries", Json(new { agentId = 0, type = 99, content = "" }));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("\"agentId\"", body, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("\"type\"", body, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("\"content\"", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Post_UnknownAgent_ReturnsMessage400()
    {
        using var http = _host.CreateClient();

        var response = await http.PostAsync("/api/v1/MemoryEntries", Json(Body(999999, 1, "Agent 不存在")));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("Agent 不存在。", await ReadMessageAsync(response));
    }
}
