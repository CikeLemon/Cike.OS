using System.Net;
using System.Net.Http.Json;
using Cike.Data;
using Cike.OS.Application.Contracts.ModelProviders.Dtos;
using Cike.OS.Domain.Shared.Enums;
using Cike.OS.Domain.Shared.ValueObjects;
using Cike.OS.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Cike.OS.Tests;

public class ModelProviderHttpTests(ServiceOpenTestHost host) : IClassFixture<ServiceOpenTestHost>
{
    private const string BaseUrl = "/api/v1/ModelProviders";

    [Fact]
    public async Task Create_GetDetail_Update_Delete_RoundTrip()
    {
        var client = await host.CreateClientAsync();
        var create = new CreateModelProviderDto
        {
            Name = "智谱",
            Protocol = ModelProviderProtocol.OpenAIChatCompletion,
            BaseUrl = "https://open.bigmodel.cn/api/paas/v4",
            ApiKey = "sk-test",
            Setting = new OpenAIChatCompletionModelProviderSetting { Organization = "org-1" },
            Models = [new ModelItemDto { Name = "glm-4", Description = "通用" }],
        };

        var created = await client.PostAsJsonAsync(BaseUrl, create);
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        var id = await created.Content.ReadFromJsonAsync<string>();

        var detail = await client.GetFromJsonAsync<ModelProviderDetailDto>($"{BaseUrl}/{id}");
        Assert.NotNull(detail);
        Assert.Equal("智谱", detail.Name);
        Assert.Equal("sk-test", detail.ApiKey);
        Assert.Equal("org-1", ((OpenAIChatCompletionModelProviderSetting)detail.Setting).Organization);
        Assert.Single(detail.Models);

        var update = new UpdateModelProviderDto
        {
            Name = "智谱",
            Protocol = ModelProviderProtocol.Anthropic,
            BaseUrl = "https://api.anthropic.com",
            ApiKey = "sk-new",
            Setting = new AnthropicModelProviderSetting { Version = "2023-06-01" },
            Models =
            [
                new ModelItemDto { Name = "glm-4", Description = "改了描述" },
                new ModelItemDto { Name = "glm-4-air" },
            ],
        };
        var updated = await client.PutAsJsonAsync($"{BaseUrl}/{id}", update);
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);

        detail = await client.GetFromJsonAsync<ModelProviderDetailDto>($"{BaseUrl}/{id}");
        Assert.Equal(ModelProviderProtocol.Anthropic, detail!.Protocol);
        Assert.Equal(2, detail.Models.Count);
        Assert.Equal("改了描述", detail.Models.Single(x => x.Name == "glm-4").Description);

        var deleted = await client.DeleteAsync($"{BaseUrl}/{id}");
        Assert.Equal(HttpStatusCode.OK, deleted.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"{BaseUrl}/{id}")).StatusCode);
    }

    [Fact]
    public async Task Delete_CascadesModels()
    {
        var client = await host.CreateClientAsync();
        var id = await CreateProviderAsync(client, "级联", [new ModelItemDto { Name = "m1" }]);

        await client.DeleteAsync($"{BaseUrl}/{id}");

        using var scope = host.Services.CreateScope();
        using (scope.ServiceProvider.GetRequiredService<IDataFilter>().Disable<ISoftDelete>())
        {
            var models = await scope.ServiceProvider.GetRequiredService<CikeOSDbContext>()
                .Models.IgnoreQueryFilters().ToListAsync();
            Assert.Contains(models, x => x.ModelProviderId.ToString() == id && x.IsDeleted);
        }
    }

    [Fact]
    public async Task Create_DuplicateName_Returns400Text()
    {
        var client = await host.CreateClientAsync();
        await CreateProviderAsync(client, "重名");

        var response = await client.PostAsJsonAsync(BaseUrl, ValidCreate("重名"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("已存在", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Create_InvalidBaseUrl_ReturnsProblemDetails()
    {
        var client = await host.CreateClientAsync();

        var response = await client.PostAsJsonAsync(BaseUrl, ValidCreate("地址非法", baseUrl: "not-a-url"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var body = await response.Content.ReadFromJsonAsync<ProblemDetailsShape>();
        Assert.Contains("baseUrl", body!.Errors.Keys);
    }

    [Fact]
    public async Task Create_SettingOfAnotherProtocol_ReturnsProblemDetails()
    {
        var client = await host.CreateClientAsync();
        var dto = ValidCreate("协议不匹配");
        dto.Setting = new AnthropicModelProviderSetting();

        var response = await client.PostAsJsonAsync(BaseUrl, dto);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("不一致", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task PagedList_KeywordAndModelCount()
    {
        var client = await host.CreateClientAsync();
        var id = await CreateProviderAsync(client, "检索甲", [new ModelItemDto { Name = "a" }, new ModelItemDto { Name = "b" }]);
        await CreateProviderAsync(client, "检索乙");

        var page = await client.GetFromJsonAsync<PagedResultDto<ModelProviderItemDto>>($"{BaseUrl}/PagedList?keyword=检索甲&Page=1&PageSize=10&Sorting=Name asc");

        Assert.Equal(1, page!.Total);
        Assert.Equal(id, page.Items[0].Id.ToString());
        Assert.Equal(2, page.Items[0].ModelCount);
    }

    [Fact]
    public async Task ModelOptionList_GroupsByProvider_FiltersEmptyAndOrdersById()
    {
        var client = await host.CreateClientAsync();
        var first = await CreateProviderAsync(client, "选项甲", [new ModelItemDto { Name = "b-model", SupportsImages = true }, new ModelItemDto { Name = "a-model" }]);
        await CreateProviderAsync(client, "选项空");
        var second = await CreateProviderAsync(client, "选项乙", [new ModelItemDto { Name = "c-model" }]);

        var json = await client.GetStringAsync($"{BaseUrl}/ModelOptionList");
        var groups = (await client.GetFromJsonAsync<List<ModelProviderOptionItemDto>>($"{BaseUrl}/ModelOptionList"))!;

        // 没有模型的提供方不进候选
        Assert.Equal([first, second], groups.Select(x => x.Id.ToString()));
        Assert.Equal("选项甲", groups[0].Name);
        Assert.Equal(ModelProviderProtocol.OpenAIChatCompletion, groups[0].Protocol);
        // 模型按 Id 序（写入序），不按名称序
        Assert.Equal(["b-model", "a-model"], groups[0].Models.Select(x => x.Name));
        Assert.True(groups[0].Models[0].SupportsImages);
        Assert.False(groups[0].Models[1].SupportsImages);
        Assert.Equal(["c-model"], groups[1].Models.Select(x => x.Name));
        // 对话页契约不带管理端字段
        Assert.DoesNotContain("apiKey", json);
        Assert.DoesNotContain("baseUrl", json);
    }

    [Fact]
    public async Task PullModels_SendsProtocolHeadersAndReturnsNames()
    {
        var client = await host.CreateClientAsync();
        host.HttpHandler.ClearRequests();
        host.HttpHandler.Respond = _ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("""{"data":[{"id":"gpt-4"},{"id":"gpt-4o"}]}"""),
        };

        var names = await client.PostAsJsonAsync($"{BaseUrl}/PullModels", new PullModelsDto
        {
            Protocol = ModelProviderProtocol.OpenAIChatCompletion,
            BaseUrl = "https://api.openai.com/v1/",
            ApiKey = "sk-openai",
            Setting = new OpenAIChatCompletionModelProviderSetting(),
        });

        Assert.Equal(["gpt-4", "gpt-4o"], await names.Content.ReadFromJsonAsync<List<string>>());
        var request = host.HttpHandler.Requests.Single();
        Assert.Equal("https://api.openai.com/v1/models", request.Uri.ToString());
        Assert.Equal("Bearer sk-openai", request.Headers["Authorization"]);

        host.HttpHandler.Respond = _ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("""{"data":[{"id":"claude-3"}]}"""),
        };
        await client.PostAsJsonAsync($"{BaseUrl}/PullModels", new PullModelsDto
        {
            Protocol = ModelProviderProtocol.Anthropic,
            BaseUrl = "https://api.anthropic.com",
            ApiKey = "sk-ant",
            Setting = new AnthropicModelProviderSetting { Version = "2023-06-01" },
        });

        request = host.HttpHandler.Requests.Last();
        Assert.Equal("sk-ant", request.Headers["x-api-key"]);
        Assert.Equal("2023-06-01", request.Headers["anthropic-version"]);
    }

    [Fact]
    public async Task PullModels_ProviderError_Returns400Text()
    {
        var client = await host.CreateClientAsync();
        host.HttpHandler.Respond = _ => new HttpResponseMessage(HttpStatusCode.Unauthorized);

        var response = await client.PostAsJsonAsync($"{BaseUrl}/PullModels", new PullModelsDto
        {
            Protocol = ModelProviderProtocol.OpenAIChatCompletion,
            BaseUrl = "https://api.openai.com/v1",
            ApiKey = "bad",
            Setting = new OpenAIChatCompletionModelProviderSetting(),
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("拉取模型失败", await response.Content.ReadAsStringAsync());
    }

    private static CreateModelProviderDto ValidCreate(string name, string baseUrl = "https://example.com/v1") => new()
    {
        Name = name,
        Protocol = ModelProviderProtocol.OpenAIChatCompletion,
        BaseUrl = baseUrl,
        ApiKey = "sk",
        Setting = new OpenAIChatCompletionModelProviderSetting(),
    };

    private static async Task<string> CreateProviderAsync(HttpClient client, string name, List<ModelItemDto>? models = null)
    {
        var dto = ValidCreate(name);
        dto.Models = models ?? [];
        var created = await client.PostAsJsonAsync(BaseUrl, dto);
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        return (await created.Content.ReadFromJsonAsync<string>())!;
    }

    private sealed class ProblemDetailsShape
    {
        public Dictionary<string, string[]> Errors { get; set; } = [];
    }
}
