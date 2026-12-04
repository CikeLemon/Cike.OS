using System.Net;
using System.Net.Http.Json;
using Cike.OS.Application.Contracts.ToolPackages.Dtos;
using Cike.OS.Application.Contracts.Tools.Dtos;
using Cike.OS.Application.Contracts.UserToolPackages.Dtos;
using Cike.OS.Application.Contracts.UserTools.Dtos;
using Cike.OS.Domain.Entities;
using Cike.OS.Domain.Shared.Enums;
using Cike.OS.Domain.Shared.ValueObjects;
using Cike.Security;

namespace Cike.OS.Tests;

public class UserToolHttpTests(ServiceOpenTestHost host) : IClassFixture<ServiceOpenTestHost>
{
    private const string PackageBaseUrl = "/api/v1/UserToolPackages";
    private const string ToolBaseUrl = "/api/v1/UserTools";

    [Fact]
    public async Task Install_CreatesARowPerTool_AndStoresSubmittedValues()
    {
        var client = await host.CreateClientAsync();
        var packageId = await CreatePackageAsync(client, "inst-full");
        var plain = await CreateToolAsync(client, packageId, "inst-plain", "无参数", []);
        var keyed = await CreateToolAsync(client, packageId, "inst-keyed", "带必填", [Required("api_key")]);

        var installed = await client.PostAsJsonAsync($"{PackageBaseUrl}/Install", new InstallUserToolPackageDto
        {
            ToolPackageId = long.Parse(packageId),
            Tools = [new InstallUserToolValuesDto { ToolId = long.Parse(keyed), Values = new() { ["api_key"] = "sk-1" } }],
        });
        Assert.Equal(HttpStatusCode.OK, installed.StatusCode);
        var installId = (await installed.Content.ReadFromJsonAsync<string>())!;

        var detail = await client.GetFromJsonAsync<UserToolPackageDetailDto>($"{PackageBaseUrl}/{installId}");
        Assert.Equal("inst-full", detail!.Code);
        Assert.Equal(2, detail.Tools.Count);
        Assert.All(detail.Tools, tool => Assert.True(tool.Enabled));
        Assert.Equal("sk-1", detail.Tools.Single(x => x.ToolId == long.Parse(keyed)).Values["api_key"]);
        Assert.Equal(long.Parse(packageId), detail.ToolPackageId);
    }

    [Fact]
    public async Task Install_MissingRequiredValue_LeavesThatToolDisabled()
    {
        var client = await host.CreateClientAsync();
        var packageId = await CreatePackageAsync(client, "inst-partial");
        var plain = await CreateToolAsync(client, packageId, "part-plain", "无参数", []);
        var keyed = await CreateToolAsync(client, packageId, "part-keyed", "带必填", [Required("api_key")]);

        var installed = await client.PostAsJsonAsync($"{PackageBaseUrl}/Install", new InstallUserToolPackageDto
        {
            ToolPackageId = long.Parse(packageId),
        });
        var installId = (await installed.Content.ReadFromJsonAsync<string>())!;

        var detail = await client.GetFromJsonAsync<UserToolPackageDetailDto>($"{PackageBaseUrl}/{installId}");
        Assert.True(detail!.Tools.Single(x => x.ToolId == long.Parse(plain)).Enabled);
        Assert.False(detail.Tools.Single(x => x.ToolId == long.Parse(keyed)).Enabled);
    }

    [Fact]
    public async Task Install_RejectsDuplicateMissingPackageForeignToolAndUnknownParameter()
    {
        var client = await host.CreateClientAsync();
        var packageId = await CreatePackageAsync(client, "inst-bad");
        var toolId = await CreateToolAsync(client, packageId, "bad-tool", "工具", [Required("api_key")]);
        var otherPackageId = await CreatePackageAsync(client, "inst-bad-other");
        var otherToolId = await CreateToolAsync(client, otherPackageId, "bad-other", "别的包的工具", []);
        Assert.Equal(HttpStatusCode.OK, (await InstallAsync(client, packageId)).StatusCode);

        var duplicate = await InstallAsync(client, packageId);
        Assert.Equal(HttpStatusCode.BadRequest, duplicate.StatusCode);
        Assert.Contains("已经安装", await duplicate.Content.ReadAsStringAsync());

        var missingPackage = await client.PostAsJsonAsync($"{PackageBaseUrl}/Install", new InstallUserToolPackageDto { ToolPackageId = 999_999 });
        Assert.Equal(HttpStatusCode.BadRequest, missingPackage.StatusCode);
        Assert.Contains("工具包不存在", await missingPackage.Content.ReadAsStringAsync());

        var foreignTool = await client.PostAsJsonAsync($"{PackageBaseUrl}/Install", new InstallUserToolPackageDto
        {
            ToolPackageId = long.Parse(otherPackageId),
            Tools = [new InstallUserToolValuesDto { ToolId = long.Parse(toolId) }],
        });
        Assert.Equal(HttpStatusCode.BadRequest, foreignTool.StatusCode);
        Assert.Contains("不属于这个工具包", await foreignTool.Content.ReadAsStringAsync());

        var unknownParameter = await client.PostAsJsonAsync($"{PackageBaseUrl}/Install", new InstallUserToolPackageDto
        {
            ToolPackageId = long.Parse(otherPackageId),
            Tools = [new InstallUserToolValuesDto { ToolId = long.Parse(otherToolId), Values = new() { ["nope"] = "x" } }],
        });
        Assert.Equal(HttpStatusCode.BadRequest, unknownParameter.StatusCode);
        Assert.Contains("没有编码为", await unknownParameter.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Install_RejectsEmptyParameterCode()
    {
        var client = await host.CreateClientAsync();
        var packageId = await CreatePackageAsync(client, "inst-empty-code");
        var toolId = await CreateToolAsync(client, packageId, "empty-code-tool", "工具", [Required("api_key")]);

        var response = await client.PostAsJsonAsync($"{PackageBaseUrl}/Install", new InstallUserToolPackageDto
        {
            ToolPackageId = long.Parse(packageId),
            Tools = [new InstallUserToolValuesDto { ToolId = long.Parse(toolId), Values = new() { [" "] = "x" } }],
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("参数编码不能为空", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task InstallableList_ExcludesInstalledPackages_AndMatchesNameOrCode()
    {
        var client = await host.CreateClientAsync();
        var packageId = await CreatePackageAsync(client, "cand-code", "cand-name");
        var otherPackageId = await CreatePackageAsync(client, "cand-other", "cand-other-name");

        var before = await client.GetFromJsonAsync<PagedResultDto<InstallableToolPackageItemDto>>($"{PackageBaseUrl}/InstallablePagedList?keyword=cand-&Page=1&PageSize=10");
        Assert.Equal(2, before!.Total);
        Assert.Contains(before.Items, x => x.Code == "cand-code");

        Assert.Equal(HttpStatusCode.OK, (await InstallAsync(client, packageId)).StatusCode);

        var after = await client.GetFromJsonAsync<PagedResultDto<InstallableToolPackageItemDto>>($"{PackageBaseUrl}/InstallablePagedList?keyword=cand-&Page=1&PageSize=10");
        var remaining = Assert.Single(after!.Items);
        Assert.Equal("cand-other", remaining.Code);
        Assert.Equal(long.Parse(otherPackageId), remaining.ToolPackageId);

        var byName = await client.GetFromJsonAsync<PagedResultDto<InstallableToolPackageItemDto>>($"{PackageBaseUrl}/InstallablePagedList?keyword=cand-other-name&Page=1&PageSize=10");
        Assert.Equal(1, byName!.Total);
    }

    [Fact]
    public async Task InstallableDetail_ReturnsOnlyToolsWithParameters_AndHidesInstalledPackage()
    {
        var client = await host.CreateClientAsync();
        var packageId = await CreatePackageAsync(client, "cand-detail");
        await CreateToolAsync(client, packageId, "cd-plain", "无参数", []);
        await CreateToolAsync(client, packageId, "cd-keyed", "带参数", [Required("api_key"), Optional("city")]);

        var detail = await client.GetFromJsonAsync<InstallableToolPackageDetailDto>($"{PackageBaseUrl}/InstallableDetail?toolPackageId={packageId}");
        Assert.Equal(2, detail!.ToolCount);
        var tool = Assert.Single(detail.Tools);
        Assert.Equal("cd-keyed", tool.Code);
        Assert.Equal(2, tool.Parameters.Count);

        Assert.Equal(HttpStatusCode.OK, (await InstallAsync(client, packageId)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"{PackageBaseUrl}/InstallableDetail?toolPackageId={packageId}")).StatusCode);
    }

    [Fact]
    public async Task Detail_ListsToolsAddedAfterInstallAsDisabled()
    {
        var client = await host.CreateClientAsync();
        var packageId = await CreatePackageAsync(client, "grow-pkg");
        await CreateToolAsync(client, packageId, "grow-first", "第一个", []);
        var installId = await InstallAndGetIdAsync(client, packageId);

        var addedLater = await CreateToolAsync(client, packageId, "grow-later", "后加的", []);

        var detail = await client.GetFromJsonAsync<UserToolPackageDetailDto>($"{PackageBaseUrl}/{installId}");
        Assert.Equal(2, detail!.Tools.Count);
        var later = detail.Tools.Single(x => x.ToolId == long.Parse(addedLater));
        Assert.False(later.Enabled);
        Assert.Empty(later.Values);
    }

    [Fact]
    public async Task PagedList_MatchesPackageKeyword_AndFillsToolAndEnabledCounts()
    {
        var client = await host.CreateClientAsync();
        var packageId = await CreatePackageAsync(client, "my-list-code", "my-list-name");
        await CreateToolAsync(client, packageId, "ml-one", "一", []);
        await CreateToolAsync(client, packageId, "ml-two", "二", []);
        var installId = await InstallAndGetIdAsync(client, packageId);

        var page = await client.GetFromJsonAsync<PagedResultDto<UserToolPackageItemDto>>($"{PackageBaseUrl}/PagedList?keyword=my-list-code&Page=1&PageSize=10");
        var item = Assert.Single(page!.Items);
        Assert.Equal(long.Parse(installId), item.Id);
        Assert.Equal("my-list-name", item.Name);
        Assert.Equal(2, item.ToolCount);
        Assert.Equal(2, item.EnabledCount);
    }

    [Fact]
    public async Task Update_EnablesToolWithoutRow_AndSavesValues()
    {
        var client = await host.CreateClientAsync();
        var packageId = await CreatePackageAsync(client, "upd-pkg");
        var toolId = await CreateToolAsync(client, packageId, "upd-tool", "工具", [Required("api_key")]);
        var installId = await InstallAndGetIdAsync(client, packageId);
        Assert.False((await GetDetailAsync(client, installId)).Tools.Single().Enabled);

        var response = await client.PutAsJsonAsync($"{ToolBaseUrl}/{toolId}", new UpdateUserToolDto
        {
            Enabled = true,
            Values = new() { ["api_key"] = "sk-later" },
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var tool = (await GetDetailAsync(client, installId)).Tools.Single();
        Assert.True(tool.Enabled);
        Assert.Equal("sk-later", tool.Values["api_key"]);
    }

    [Fact]
    public async Task Update_EnabledWithoutRequiredValues_IsAllowed()
    {
        var client = await host.CreateClientAsync();
        var packageId = await CreatePackageAsync(client, "upd-pure");
        var toolId = await CreateToolAsync(client, packageId, "pure-tool", "纯开关", [Required("api_key")]);
        var installId = await InstallAndGetIdAsync(client, packageId);

        var response = await client.PutAsJsonAsync($"{ToolBaseUrl}/{toolId}", new UpdateUserToolDto { Enabled = true });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True((await GetDetailAsync(client, installId)).Tools.Single().Enabled);
    }

    [Fact]
    public async Task Update_RejectsUnknownToolUnknownParameterAndUninstalledPackage()
    {
        var client = await host.CreateClientAsync();
        var packageId = await CreatePackageAsync(client, "upd-bad");
        var toolId = await CreateToolAsync(client, packageId, "upd-bad-tool", "工具", [Required("api_key")]);
        var notInstalled = await CreateToolAsync(client, await CreatePackageAsync(client, "upd-not-installed"), "ni-tool", "没装的包", []);

        var unknownTool = await client.PutAsJsonAsync($"{ToolBaseUrl}/999999", new UpdateUserToolDto { Enabled = true });
        Assert.Equal(HttpStatusCode.BadRequest, unknownTool.StatusCode);
        Assert.Contains("工具不存在", await unknownTool.Content.ReadAsStringAsync());

        var unknownParameter = await client.PutAsJsonAsync($"{ToolBaseUrl}/{toolId}", new UpdateUserToolDto
        {
            Enabled = true,
            Values = new() { ["nope"] = "x" },
        });
        Assert.Equal(HttpStatusCode.BadRequest, unknownParameter.StatusCode);
        Assert.Contains("没有编码为", await unknownParameter.Content.ReadAsStringAsync());

        var notInstalledResponse = await client.PutAsJsonAsync($"{ToolBaseUrl}/{notInstalled}", new UpdateUserToolDto { Enabled = true });
        Assert.Equal(HttpStatusCode.BadRequest, notInstalledResponse.StatusCode);
        Assert.Contains("请先安装", await notInstalledResponse.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task EnabledList_ReturnsOnlyEnabledToolsOfCurrentUser()
    {
        var client = await host.CreateClientAsync();
        var packageId = await CreatePackageAsync(client, "enabled-pkg");
        var plain = await CreateToolAsync(client, packageId, "en-plain", "无参数", []);
        var keyed = await CreateToolAsync(client, packageId, "en-keyed", "带必填", [Required("api_key")]);
        await InstallAndGetIdAsync(client, packageId, values: (keyed, "api_key", "sk-enabled"));

        var enabled = await client.GetFromJsonAsync<List<EnabledToolItemDto>>($"{ToolBaseUrl}/EnabledList");
        var listed = enabled!.Where(x => x.Code is "en-plain" or "en-keyed").ToList();
        Assert.Equal(2, listed.Count);
        Assert.Equal("sk-enabled", listed.Single(x => x.Code == "en-keyed").Values["api_key"]);
        Assert.NotNull(listed.Single(x => x.Code == "en-plain").Setting);

        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync($"{ToolBaseUrl}/{plain}", new UpdateUserToolDto { Enabled = false })).StatusCode);
        enabled = await client.GetFromJsonAsync<List<EnabledToolItemDto>>($"{ToolBaseUrl}/EnabledList");
        Assert.DoesNotContain(enabled!, x => x.Code == "en-plain");
    }

    [Fact]
    public async Task Uninstall_SoftDeletesInstallAndToolRows_AndPackageBecomesInstallableAgain()
    {
        var client = await host.CreateClientAsync();
        var packageId = await CreatePackageAsync(client, "uninstall-pkg");
        var toolId = await CreateToolAsync(client, packageId, "un-tool", "工具", [Required("api_key")]);
        var installId = await InstallAndGetIdAsync(client, packageId, values: (toolId, "api_key", "sk-gone"));

        var response = await client.DeleteAsync($"{PackageBaseUrl}/{installId}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"{PackageBaseUrl}/{installId}")).StatusCode);

        using var scope = host.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<CikeOSDbContext>();
        var dataFilter = scope.ServiceProvider.GetRequiredService<IDataFilter>();
        using (dataFilter.Disable<ISoftDelete>())
        {
            var installRow = await dbContext.UserToolPackages.IgnoreQueryFilters().SingleAsync(x => x.Id == long.Parse(installId));
            var toolRow = await dbContext.UserTools.IgnoreQueryFilters().SingleAsync(x => x.ToolId == long.Parse(toolId));
            Assert.True(installRow.IsDeleted);
            Assert.True(toolRow.IsDeleted);
        }

        var installable = await client.GetFromJsonAsync<PagedResultDto<InstallableToolPackageItemDto>>($"{PackageBaseUrl}/InstallablePagedList?keyword=uninstall-pkg&Page=1&PageSize=10");
        Assert.Equal(1, installable!.Total);
    }

    [Fact]
    public async Task Reinstall_StartsFromEmptyValues()
    {
        var client = await host.CreateClientAsync();
        var packageId = await CreatePackageAsync(client, "reinstall-pkg");
        var toolId = await CreateToolAsync(client, packageId, "re-tool", "工具", [Required("api_key")]);
        var first = await InstallAndGetIdAsync(client, packageId, values: (toolId, "api_key", "sk-first"));

        Assert.Equal(HttpStatusCode.OK, (await client.DeleteAsync($"{PackageBaseUrl}/{first}")).StatusCode);
        var second = await InstallAndGetIdAsync(client, packageId);

        var tool = (await GetDetailAsync(client, second)).Tools.Single();
        Assert.False(tool.Enabled);
        Assert.Empty(tool.Values);
    }

    [Fact]
    public async Task AnotherUser_CannotReadOrUninstallMyRecords()
    {
        var client = await host.CreateClientAsync();
        var packageId = await CreatePackageAsync(client, "isolated-pkg");
        var toolId = await CreateToolAsync(client, packageId, "iso-tool", "工具", []);
        var installId = await InstallAndGetIdAsync(client, packageId);

        using var other = host.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            services.Replace(ServiceDescriptor.Singleton<ICurrentUser>(new NamedCurrentUser("other-user")))));
        var otherClient = other.CreateClient();

        Assert.Equal(HttpStatusCode.NotFound, (await otherClient.GetAsync($"{PackageBaseUrl}/{installId}")).StatusCode);

        var page = await otherClient.GetFromJsonAsync<PagedResultDto<UserToolPackageItemDto>>($"{PackageBaseUrl}/PagedList?keyword=isolated-pkg&Page=1&PageSize=10");
        Assert.Equal(0, page!.Total);

        Assert.Equal(HttpStatusCode.BadRequest, (await otherClient.DeleteAsync($"{PackageBaseUrl}/{installId}")).StatusCode);

        var enabled = await otherClient.GetFromJsonAsync<List<EnabledToolItemDto>>($"{ToolBaseUrl}/EnabledList");
        Assert.DoesNotContain(enabled!, x => x.Code == "iso-tool");

        // 平台目录对另一个用户仍然可安装
        var installable = await otherClient.GetFromJsonAsync<PagedResultDto<InstallableToolPackageItemDto>>($"{PackageBaseUrl}/InstallablePagedList?keyword=isolated-pkg&Page=1&PageSize=10");
        Assert.Equal(1, installable!.Total);
        Assert.Equal(HttpStatusCode.OK, (await otherClient.PostAsJsonAsync($"{PackageBaseUrl}/Install", new InstallUserToolPackageDto { ToolPackageId = long.Parse(packageId) })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await otherClient.PutAsJsonAsync($"{ToolBaseUrl}/{toolId}", new UpdateUserToolDto { Enabled = false })).StatusCode);
    }

    [Fact]
    public async Task AdminDeletesTool_SoftDeletesUserToolRows()
    {
        var client = await host.CreateClientAsync();
        var packageId = await CreatePackageAsync(client, "cascade-tool-pkg");
        var kept = await CreateToolAsync(client, packageId, "cas-kept", "保留", []);
        var removed = await CreateToolAsync(client, packageId, "cas-removed", "被删", []);
        var installId = await InstallAndGetIdAsync(client, packageId);

        Assert.Equal(HttpStatusCode.OK, (await client.DeleteAsync($"/api/v1/Tools/{removed}")).StatusCode);

        var detail = await GetDetailAsync(client, installId);
        var tool = Assert.Single(detail.Tools);
        Assert.Equal(long.Parse(kept), tool.ToolId);

        using var scope = host.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<CikeOSDbContext>();
        var dataFilter = scope.ServiceProvider.GetRequiredService<IDataFilter>();
        using (dataFilter.Disable<ISoftDelete>())
        {
            var row = await dbContext.UserTools.IgnoreQueryFilters().SingleAsync(x => x.ToolId == long.Parse(removed));
            Assert.True(row.IsDeleted);
        }
    }

    [Fact]
    public async Task AdminDeletesPackage_SoftDeletesInstallRecords()
    {
        var client = await host.CreateClientAsync();
        var packageId = await CreatePackageAsync(client, "cascade-pkg-pkg");
        var installId = await InstallAndGetIdAsync(client, packageId);

        Assert.Equal(HttpStatusCode.OK, (await client.DeleteAsync($"/api/v1/ToolPackages/{packageId}")).StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"{PackageBaseUrl}/{installId}")).StatusCode);
        using var scope = host.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<CikeOSDbContext>();
        var dataFilter = scope.ServiceProvider.GetRequiredService<IDataFilter>();
        using (dataFilter.Disable<ISoftDelete>())
        {
            Assert.True((await dbContext.UserToolPackages.IgnoreQueryFilters().SingleAsync(x => x.Id == long.Parse(installId))).IsDeleted);
        }
    }

    private static async Task<UserToolPackageDetailDto> GetDetailAsync(HttpClient client, string installId)
    {
        var detail = await client.GetFromJsonAsync<UserToolPackageDetailDto>($"{PackageBaseUrl}/{installId}");
        return detail!;
    }

    private static async Task<string> InstallAndGetIdAsync(HttpClient client, string packageId, (string ToolId, string Code, string Value)? values = null)
    {
        var dto = new InstallUserToolPackageDto { ToolPackageId = long.Parse(packageId) };
        if (values is { } value)
        {
            dto.Tools = [new InstallUserToolValuesDto { ToolId = long.Parse(value.ToolId), Values = new() { [value.Code] = value.Value } }];
        }

        var response = await client.PostAsJsonAsync($"{PackageBaseUrl}/Install", dto);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<string>())!;
    }

    private static Task<HttpResponseMessage> InstallAsync(HttpClient client, string packageId)
    {
        return client.PostAsJsonAsync($"{PackageBaseUrl}/Install", new InstallUserToolPackageDto { ToolPackageId = long.Parse(packageId) });
    }

    private static async Task<string> CreatePackageAsync(HttpClient client, string code, string? name = null)
    {
        var created = await client.PostAsJsonAsync("/api/v1/ToolPackages", new CreateToolPackageDto { Code = code, Name = name ?? code });
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        return (await created.Content.ReadFromJsonAsync<string>())!;
    }

    private static async Task<string> CreateToolAsync(HttpClient client, string packageId, string code, string name, List<ToolParameterDefinition> parameters)
    {
        var created = await client.PostAsJsonAsync("/api/v1/Tools", new CreateToolDto
        {
            ToolPackageId = long.Parse(packageId),
            Code = code,
            Name = name,
            Type = ToolType.HttpMcp,
            Parameters = parameters,
            Setting = new HttpMcpToolSetting { Name = "mcp", Endpoint = "https://example.com/mcp" },
        });
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        return (await created.Content.ReadFromJsonAsync<string>())!;
    }

    private static ToolParameterDefinition Required(string code) => new() { Code = code, Name = code, Required = true, Sensitive = true };

    private static ToolParameterDefinition Optional(string code) => new() { Code = code, Name = code };

    private sealed class NamedCurrentUser(string id) : ICurrentUser
    {
        public string? Id => id;

        public string? UserName => id;

        public string? Name => id;

        public string? NickName => null;

        public string? PhoneNumber => null;

        public string? Email => null;

        public long? TenantId => null;

        public string[] Roles { get; } = [];

        public bool IsAuthorization => false;
    }
}
