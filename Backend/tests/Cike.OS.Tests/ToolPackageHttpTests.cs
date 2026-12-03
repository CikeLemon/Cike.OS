using System.Net;
using System.Net.Http.Json;
using Cike.OS.Application.Contracts.ToolPackages.Dtos;
using Cike.OS.Application.Contracts.Tools.Dtos;
using Cike.OS.Domain.Shared.Enums;
using Cike.OS.Domain.Shared.ValueObjects;

namespace Cike.OS.Tests;

public class ToolPackageHttpTests(ServiceOpenTestHost host) : IClassFixture<ServiceOpenTestHost>
{
    private const string BaseUrl = "/api/v1/ToolPackages";

    [Fact]
    public async Task Create_GetDetail_Update_Delete_RoundTrip()
    {
        var client = await host.CreateClientAsync();

        var created = await client.PostAsJsonAsync(BaseUrl, new CreateToolPackageDto { Code = "office", Name = "办公工具", Description = "d", Icon = "briefcase" });
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        var id = (await created.Content.ReadFromJsonAsync<string>())!;

        var detail = await client.GetFromJsonAsync<ToolPackageDetailDto>($"{BaseUrl}/{id}");
        Assert.Equal("office", detail!.Code);
        Assert.Equal("briefcase", detail.Icon);
        Assert.Equal(0, detail.ToolCount);

        var updated = await client.PutAsJsonAsync($"{BaseUrl}/{id}", new UpdateToolPackageDto { Name = "办公工具箱", Description = "d2", Icon = "box" });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);

        detail = await client.GetFromJsonAsync<ToolPackageDetailDto>($"{BaseUrl}/{id}");
        Assert.Equal("office", detail!.Code);
        Assert.Equal("办公工具箱", detail.Name);
        Assert.Equal("box", detail.Icon);

        var deleted = await client.DeleteAsync($"{BaseUrl}/{id}");
        Assert.Equal(HttpStatusCode.OK, deleted.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"{BaseUrl}/{id}")).StatusCode);
    }

    [Fact]
    public async Task Create_DuplicateCodeOrName_Returns400Text()
    {
        var client = await host.CreateClientAsync();
        await CreatePackageAsync(client, "dup-code", "dup-name");

        var byCode = await client.PostAsJsonAsync(BaseUrl, new CreateToolPackageDto { Code = "dup-code", Name = "other" });
        Assert.Equal(HttpStatusCode.BadRequest, byCode.StatusCode);
        Assert.Contains("编码", await byCode.Content.ReadAsStringAsync());

        var byName = await client.PostAsJsonAsync(BaseUrl, new CreateToolPackageDto { Code = "other", Name = "dup-name" });
        Assert.Equal(HttpStatusCode.BadRequest, byName.StatusCode);
        Assert.Contains("名称", await byName.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Update_DuplicateName_Returns400Text()
    {
        var client = await host.CreateClientAsync();
        await CreatePackageAsync(client, "upd-a", "upd-a");
        var id = await CreatePackageAsync(client, "upd-b", "upd-b");

        var response = await client.PutAsJsonAsync($"{BaseUrl}/{id}", new UpdateToolPackageDto { Name = "upd-a" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Delete_WithTools_Returns400Text()
    {
        var client = await host.CreateClientAsync();
        var packageId = await CreatePackageAsync(client, "has-tools", "有工具");
        var toolCreated = await client.PostAsJsonAsync("/api/v1/Tools", ValidHttpTool(long.Parse(packageId), "t1", "工具一"));
        Assert.Equal(HttpStatusCode.OK, toolCreated.StatusCode);

        var response = await client.DeleteAsync($"{BaseUrl}/{packageId}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("先清空", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task PagedList_KeywordMatchesNameOrCode_AndFillsToolCount()
    {
        var client = await host.CreateClientAsync();
        var packageId = await CreatePackageAsync(client, "kw-code", "kw-name");
        var toolCreated = await client.PostAsJsonAsync("/api/v1/Tools", ValidHttpTool(long.Parse(packageId), "kw-tool", "kw-tool"));
        Assert.Equal(HttpStatusCode.OK, toolCreated.StatusCode);

        var byCode = await client.GetFromJsonAsync<PagedResultDto<ToolPackageItemDto>>($"{BaseUrl}/PagedList?keyword=kw-code&Page=1&PageSize=10");
        var byName = await client.GetFromJsonAsync<PagedResultDto<ToolPackageItemDto>>($"{BaseUrl}/PagedList?keyword=kw-name&Page=1&PageSize=10");

        Assert.Equal(1, byCode!.Total);
        Assert.Equal(1, byCode.Items[0].ToolCount);
        Assert.Equal(1, byName!.Total);
        Assert.Equal("kw-code", byName.Items[0].Code);
    }

    private static CreateToolDto ValidHttpTool(long packageId, string code, string name) => new()
    {
        ToolPackageId = packageId,
        Code = code,
        Name = name,
        Type = ToolType.HttpMcp,
        Setting = new HttpMcpToolSetting { Name = "mcp", Endpoint = "https://example.com/mcp" },
    };

    private static async Task<string> CreatePackageAsync(HttpClient client, string code, string name)
    {
        var created = await client.PostAsJsonAsync(BaseUrl, new CreateToolPackageDto { Code = code, Name = name });
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        return (await created.Content.ReadFromJsonAsync<string>())!;
    }
}
