using System.Net;
using System.Net.Http.Json;
using Cike.OS.Application.Contracts.ModelProviders.Dtos;
using Cike.OS.Application.Contracts.ToolPackages.Dtos;
using Cike.OS.Application.Contracts.Tools.Dtos;
using Cike.OS.Application.Contracts.UserToolPackages.Dtos;
using Cike.OS.Application.Contracts.UserTools.Dtos;
using Cike.OS.Caching;
using Cike.OS.Caching.Models;
using Cike.OS.Domain.Shared.Enums;
using Cike.OS.Domain.Shared.ValueObjects;

namespace Cike.OS.Tests;

/// <summary>
/// 缓存写时同步与手动刷新（spec 0004 / ADR 0005）。全部走既有 HTTP 宿主这一个最高接缝：
/// 调增删改端点后，从一个 scope 解析对应缓存服务读回缓存状态断言。缓存后端是内存字典替身，
/// 真实的 BaseCacheService / ToolCacheService / UserToolCacheService（含次级索引）跑在其上。
/// </summary>
public class CacheSyncHttpTests(ServiceOpenTestHost host) : IClassFixture<ServiceOpenTestHost>
{
    private const string ProviderUrl = "/api/v1/ModelProviders";
    private const string ToolUrl = "/api/v1/Tools";
    private const string PackageUrl = "/api/v1/ToolPackages";
    private const string UserToolUrl = "/api/v1/UserTools";
    private const string UserToolPackageUrl = "/api/v1/UserToolPackages";
    private const string RefreshUrl = "/api/v1/Cache/Refresh";

    [Fact]
    public async Task ModelProvider_CreateUpdateDelete_SyncsCache()
    {
        var client = await host.CreateClientAsync();
        var id = await CreateProviderAsync(client, "缓存-智谱", "sk-1", "glm-4");

        using (var scope = host.Services.CreateScope())
        {
            var cached = await Provider(scope).GetAsync(long.Parse(id));
            Assert.NotNull(cached);
            Assert.Equal("缓存-智谱", cached!.Name);
            Assert.Equal("sk-1", cached.ApiKey);
            Assert.Equal(ModelProviderProtocol.OpenAIChatCompletion, cached.Protocol);
            Assert.Equal("glm-4", Assert.Single(cached.Models).Name);
        }

        var updated = await client.PutAsJsonAsync($"{ProviderUrl}/{id}", new UpdateModelProviderDto
        {
            Name = "缓存-智谱",
            Protocol = ModelProviderProtocol.OpenAIChatCompletion,
            BaseUrl = "https://open.bigmodel.cn/api/paas/v4",
            ApiKey = "sk-2",
            Setting = new OpenAIChatCompletionModelProviderSetting(),
            Models = [new ModelItemDto { Name = "glm-4" }, new ModelItemDto { Name = "glm-5" }],
        });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);

        using (var scope = host.Services.CreateScope())
        {
            var cached = await Provider(scope).GetAsync(long.Parse(id));
            Assert.Equal("sk-2", cached!.ApiKey);
            Assert.Equal(2, cached.Models.Count);
        }

        Assert.Equal(HttpStatusCode.OK, (await client.DeleteAsync($"{ProviderUrl}/{id}")).StatusCode);
        using (var scope = host.Services.CreateScope())
        {
            Assert.Null(await Provider(scope).GetAsync(long.Parse(id)));
        }
    }

    [Fact]
    public async Task Tool_CreateUpdateDelete_SyncsCacheAndPackageIndex()
    {
        var client = await host.CreateClientAsync();
        var packageId = await CreatePackageAsync(client, "cache-tool-pkg");
        var toolId = await CreateToolAsync(client, packageId, "cache-tool", "缓存工具", [Required("api_key")]);

        using (var scope = host.Services.CreateScope())
        {
            var cache = Tools(scope);
            var cached = await cache.GetAsync(long.Parse(toolId));
            Assert.NotNull(cached);
            Assert.Equal("cache-tool", cached!.Code);
            Assert.Equal(long.Parse(packageId), cached.ToolPackageId);
            Assert.Equal("https://mcp.example.com/mcp", ((HttpMcpToolSetting)cached.Setting).Endpoint);
            Assert.Contains(await cache.GetByToolPackageIdsAsync([long.Parse(packageId)]), x => x.Id == long.Parse(toolId));
        }

        var updated = await client.PutAsJsonAsync($"{ToolUrl}/{toolId}", new UpdateToolDto
        {
            Type = ToolType.HttpMcp,
            Name = "缓存工具2",
            Setting = new HttpMcpToolSetting { Name = "mcp", Endpoint = "https://mcp2.example.com/mcp" },
        });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);

        using (var scope = host.Services.CreateScope())
        {
            var cached = await Tools(scope).GetAsync(long.Parse(toolId));
            Assert.Equal("缓存工具2", cached!.Name);
            Assert.Equal("https://mcp2.example.com/mcp", ((HttpMcpToolSetting)cached.Setting).Endpoint);
        }

        Assert.Equal(HttpStatusCode.OK, (await client.DeleteAsync($"{ToolUrl}/{toolId}")).StatusCode);
        using (var scope = host.Services.CreateScope())
        {
            var cache = Tools(scope);
            Assert.Null(await cache.GetAsync(long.Parse(toolId)));
            Assert.DoesNotContain(await cache.GetByToolPackageIdsAsync([long.Parse(packageId)]), x => x.Id == long.Parse(toolId));
        }
    }

    [Fact]
    public async Task UserTool_InstallAndUpdate_SyncsCacheAndUserIndex()
    {
        var client = await host.CreateClientAsync();
        var packageId = await CreatePackageAsync(client, "cache-ut-pkg");
        var toolId = await CreateToolAsync(client, packageId, "cache-ut-tool", "工具", [Required("api_key")]);
        await InstallAsync(client, packageId, (toolId, "api_key", "sk-cached"));
        var userId = await CurrentUserIdAsync();

        using (var scope = host.Services.CreateScope())
        {
            var entry = (await UserTools(scope).GetByUserIdAsync(userId)).Single(x => x.ToolId == long.Parse(toolId));
            Assert.True(entry.Enabled);
            Assert.Equal("sk-cached", entry.Values["api_key"]);
        }

        var updated = await client.PutAsJsonAsync($"{UserToolUrl}/{toolId}", new UpdateUserToolDto
        {
            Enabled = false,
            Values = new() { ["api_key"] = "sk-2" },
        });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);

        using (var scope = host.Services.CreateScope())
        {
            var cache = UserTools(scope);
            var entry = (await cache.GetByUserIdAsync(userId)).Single(x => x.ToolId == long.Parse(toolId));
            Assert.False(entry.Enabled);
            Assert.Equal("sk-2", entry.Values["api_key"]);
            // 按用户索引互相隔离：别的用户捞不到我的
            Assert.Empty(await cache.GetByUserIdAsync("另一个人"));
        }
    }

    [Fact]
    public async Task DeleteTool_CascadesUserToolCacheRemoval()
    {
        var client = await host.CreateClientAsync();
        var packageId = await CreatePackageAsync(client, "cache-cas-pkg");
        var toolId = await CreateToolAsync(client, packageId, "cache-cas-tool", "工具", []);
        await InstallAsync(client, packageId);
        var userId = await CurrentUserIdAsync();

        using (var scope = host.Services.CreateScope())
        {
            Assert.Contains(await UserTools(scope).GetByUserIdAsync(userId), x => x.ToolId == long.Parse(toolId));
        }

        Assert.Equal(HttpStatusCode.OK, (await client.DeleteAsync($"{ToolUrl}/{toolId}")).StatusCode);

        using (var scope = host.Services.CreateScope())
        {
            Assert.DoesNotContain(await UserTools(scope).GetByUserIdAsync(userId), x => x.ToolId == long.Parse(toolId));
            Assert.Null(await Tools(scope).GetAsync(long.Parse(toolId)));
        }
    }

    [Fact]
    public async Task Uninstall_RemovesUserToolCacheFromIndex()
    {
        var client = await host.CreateClientAsync();
        var packageId = await CreatePackageAsync(client, "cache-uninst-pkg");
        var toolId = await CreateToolAsync(client, packageId, "cache-uninst-tool", "工具", []);
        var installId = await InstallAsync(client, packageId);
        var userId = await CurrentUserIdAsync();

        Assert.Equal(HttpStatusCode.OK, (await client.DeleteAsync($"{UserToolPackageUrl}/{installId}")).StatusCode);

        using (var scope = host.Services.CreateScope())
        {
            Assert.DoesNotContain(await UserTools(scope).GetByUserIdAsync(userId), x => x.ToolId == long.Parse(toolId));
        }
    }

    [Fact]
    public async Task RefreshAll_RepopulatesThreeModulesFromDatabase()
    {
        var client = await host.CreateClientAsync();
        var providerId = await CreateProviderAsync(client, "缓存-刷新", "sk-r", "glm-r");
        var packageId = await CreatePackageAsync(client, "cache-refresh-pkg");
        var toolId = await CreateToolAsync(client, packageId, "cache-refresh-tool", "工具", []);
        await InstallAsync(client, packageId);
        var userId = await CurrentUserIdAsync();

        // 手动把三类从缓存里删掉，模拟 Redis 丢失（库里仍在）
        using (var scope = host.Services.CreateScope())
        {
            var sp = scope.ServiceProvider;
            await Provider(sp).RemoveAsync(long.Parse(providerId));
            await Tools(sp).RemoveAsync(long.Parse(toolId));
            var userCache = UserTools(sp);
            var mine = await userCache.GetByUserIdAsync(userId);
            await userCache.RemoveRangeAsync(mine.Select(x => x.Id));
        }

        using (var scope = host.Services.CreateScope())
        {
            var sp = scope.ServiceProvider;
            Assert.Null(await Provider(sp).GetAsync(long.Parse(providerId)));
            Assert.Null(await Tools(sp).GetAsync(long.Parse(toolId)));
        }

        var refresh = await client.PostAsync(RefreshUrl, null);
        Assert.Equal(HttpStatusCode.OK, refresh.StatusCode);

        using (var scope = host.Services.CreateScope())
        {
            var sp = scope.ServiceProvider;

            var provider = await Provider(sp).GetAsync(long.Parse(providerId));
            Assert.NotNull(provider);
            Assert.Equal("缓存-刷新", provider!.Name);

            var toolCache = Tools(sp);
            Assert.NotNull(await toolCache.GetAsync(long.Parse(toolId)));
            Assert.Contains(await toolCache.GetByToolPackageIdsAsync([long.Parse(packageId)]), x => x.Id == long.Parse(toolId));

            Assert.Contains(await UserTools(sp).GetByUserIdAsync(userId), x => x.ToolId == long.Parse(toolId));
        }
    }

    private static ICacheService<ModelProviderCacheModel> Provider(IServiceScope scope) =>
        scope.ServiceProvider.GetRequiredService<ICacheService<ModelProviderCacheModel>>();

    private static IToolCacheService Tools(IServiceScope scope) =>
        scope.ServiceProvider.GetRequiredService<IToolCacheService>();

    private static IUserToolCacheService UserTools(IServiceScope scope) =>
        scope.ServiceProvider.GetRequiredService<IUserToolCacheService>();

    private async Task<string> CurrentUserIdAsync()
    {
        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CikeOSDbContext>();
        return await db.UserTools.IgnoreQueryFilters().Select(x => x.UserId).FirstAsync();
    }

    private static async Task<string> CreateProviderAsync(HttpClient client, string name, string apiKey, string modelName)
    {
        var created = await client.PostAsJsonAsync(ProviderUrl, new CreateModelProviderDto
        {
            Name = name,
            Protocol = ModelProviderProtocol.OpenAIChatCompletion,
            BaseUrl = "https://open.bigmodel.cn/api/paas/v4",
            ApiKey = apiKey,
            Setting = new OpenAIChatCompletionModelProviderSetting(),
            Models = [new ModelItemDto { Name = modelName }],
        });
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        return (await created.Content.ReadFromJsonAsync<string>())!;
    }

    private static async Task<string> CreatePackageAsync(HttpClient client, string code)
    {
        var created = await client.PostAsJsonAsync(PackageUrl, new CreateToolPackageDto { Code = code, Name = code });
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        return (await created.Content.ReadFromJsonAsync<string>())!;
    }

    private static async Task<string> CreateToolAsync(HttpClient client, string packageId, string code, string name, List<ToolParameterDefinition> parameters)
    {
        var created = await client.PostAsJsonAsync(ToolUrl, new CreateToolDto
        {
            ToolPackageId = long.Parse(packageId),
            Code = code,
            Name = name,
            Type = ToolType.HttpMcp,
            Parameters = parameters,
            Setting = new HttpMcpToolSetting { Name = "mcp", Endpoint = "https://mcp.example.com/mcp" },
        });
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        return (await created.Content.ReadFromJsonAsync<string>())!;
    }

    private static async Task<string> InstallAsync(HttpClient client, string packageId, (string ToolId, string Code, string Value)? values = null)
    {
        var dto = new InstallUserToolPackageDto { ToolPackageId = long.Parse(packageId) };
        if (values is { } value)
        {
            dto.Tools = [new InstallUserToolValuesDto { ToolId = long.Parse(value.ToolId), Values = new() { [value.Code] = value.Value } }];
        }

        var response = await client.PostAsJsonAsync($"{UserToolPackageUrl}/Install", dto);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<string>())!;
    }

    private static ToolParameterDefinition Required(string code) => new() { Code = code, Name = code, Required = true, Sensitive = true };
}

/// <summary>
/// 冷缓存（某一类的 id 清单键从没被写过）下的删除不应抛异常。用独立 fixture（全新宿主 = 干净缓存），
/// 覆盖 ADR 0005 强调的场景：部署后 / Redis 被清空还没调刷新时，删除路径读到 null 的 id 清单。
/// </summary>
public class ColdCacheHttpTests(ServiceOpenTestHost host) : IClassFixture<ServiceOpenTestHost>
{
    [Fact]
    public async Task Remove_OnColdCache_DoesNotThrow()
    {
        using var scope = host.Services.CreateScope();
        var sp = scope.ServiceProvider;

        await sp.GetRequiredService<ICacheService<ModelProviderCacheModel>>().RemoveAsync(123);
        await sp.GetRequiredService<IToolCacheService>().RemoveAsync(456);
        await sp.GetRequiredService<IUserToolCacheService>().RemoveRangeAsync([789]);
    }
}
