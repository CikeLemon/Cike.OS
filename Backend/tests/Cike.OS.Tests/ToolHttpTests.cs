using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using Cike.OS.Application.Contracts.ToolPackages.Dtos;
using Cike.OS.Application.Contracts.Tools.Dtos;
using Cike.OS.Domain.Shared.Enums;
using Cike.OS.Domain.Shared.ValueObjects;
using ModelContextProtocol.Client;

namespace Cike.OS.Tests;

public class ToolHttpTests(ServiceOpenTestHost host) : IClassFixture<ServiceOpenTestHost>
{
    private const string BaseUrl = "/api/v1/Tools";

    [Fact]
    public async Task HttpMcpTool_Create_Detail_Update_List_Delete()
    {
        var client = await host.CreateClientAsync();
        var packageId = await CreatePackageAsync(client, "mcp-pkg");
        var create = new CreateToolDto
        {
            ToolPackageId = long.Parse(packageId),
            Code = "search",
            Name = "搜索",
            Description = "联网搜索",
            Type = ToolType.HttpMcp,
            Parameters = [new ToolParameterDefinition { Code = "api_key", Name = "密钥", Required = true, Sensitive = true }],
            Setting = new HttpMcpToolSetting
            {
                Name = "search-server",
                Endpoint = "https://mcp.example.com/mcp",
                AdditionalHeaders = new Dictionary<string, ToolValue> { ["X-Api-Key"] = ToolValue.FromParameter("api_key") },
            },
        };

        var created = await client.PostAsJsonAsync(BaseUrl, create);
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        var id = (await created.Content.ReadFromJsonAsync<string>())!;

        var detail = await client.GetFromJsonAsync<ToolDetailDto>($"{BaseUrl}/{id}");
        Assert.Equal(ToolType.HttpMcp, detail!.Type);
        Assert.Equal(long.Parse(packageId), detail.ToolPackageId);
        var setting = Assert.IsType<HttpMcpToolSetting>(detail.Setting);
        Assert.Equal("search-server", setting.Name);
        Assert.Equal(HttpTransportMode.AutoDetect, setting.TransportMode);
        Assert.True(setting.AdditionalHeaders!["X-Api-Key"].IsParameterReference);
        Assert.Equal("api_key", setting.AdditionalHeaders["X-Api-Key"].Value);

        var list = await client.GetFromJsonAsync<List<ToolItemDto>>($"{BaseUrl}/List?toolPackageId={packageId}");
        var listed = Assert.Single(list!);
        Assert.Equal("search", listed.Code);
        Assert.Equal(1, listed.ParameterCount);

        var updated = await client.PutAsJsonAsync($"{BaseUrl}/{id}", new UpdateToolDto
        {
            Type = ToolType.HttpMcp,
            Name = "搜索2",
            Setting = new HttpMcpToolSetting { Name = "search-server", Endpoint = "https://mcp2.example.com/mcp", TransportMode = HttpTransportMode.Sse },
        });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        detail = await client.GetFromJsonAsync<ToolDetailDto>($"{BaseUrl}/{id}");
        Assert.Empty(detail!.Parameters);
        Assert.Equal(HttpTransportMode.Sse, ((HttpMcpToolSetting)detail.Setting).TransportMode);

        var deleted = await client.DeleteAsync($"{BaseUrl}/{id}");
        Assert.Equal(HttpStatusCode.OK, deleted.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"{BaseUrl}/{id}")).StatusCode);
    }

    [Fact]
    public async Task StdioMcpTool_Create_RoundTrip()
    {
        var client = await host.CreateClientAsync();
        var packageId = await CreatePackageAsync(client, "stdio-pkg");

        var created = await client.PostAsJsonAsync(BaseUrl, new CreateToolDto
        {
            ToolPackageId = long.Parse(packageId),
            Code = "fs",
            Name = "文件系统",
            Type = ToolType.StdioMcp,
            Setting = new StdioMcpToolSetting
            {
                Name = "fs-server",
                Command = "npx",
                Arguments = ["-y", "@modelcontextprotocol/server-filesystem"],
                EnvironmentVariables = new Dictionary<string, ToolValue> { ["ROOT"] = ToolValue.FromLiteral("/tmp") },
            },
        });

        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        var id = (await created.Content.ReadFromJsonAsync<string>())!;
        var detail = await client.GetFromJsonAsync<ToolDetailDto>($"{BaseUrl}/{id}");
        var setting = Assert.IsType<StdioMcpToolSetting>(detail!.Setting);
        Assert.Equal(["-y", "@modelcontextprotocol/server-filesystem"], setting.Arguments);
        Assert.Equal("/tmp", setting.EnvironmentVariables!["ROOT"].Value);
    }

    [Fact]
    public async Task Create_SettingOfAnotherType_ReturnsProblemDetails()
    {
        var client = await host.CreateClientAsync();
        var packageId = await CreatePackageAsync(client, "mismatch-pkg");

        var response = await client.PostAsJsonAsync(BaseUrl, new CreateToolDto
        {
            ToolPackageId = long.Parse(packageId),
            Code = "mismatch",
            Name = "不匹配",
            Type = ToolType.StdioMcp,
            Setting = new HttpMcpToolSetting { Name = "x", Endpoint = "https://example.com" },
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("不一致", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Create_DuplicateParameterCode_ReturnsProblemDetails()
    {
        var client = await host.CreateClientAsync();
        var packageId = await CreatePackageAsync(client, "dup-param-pkg");

        var response = await client.PostAsJsonAsync(BaseUrl, new CreateToolDto
        {
            ToolPackageId = long.Parse(packageId),
            Code = "dup-param",
            Name = "参数重复",
            Type = ToolType.HttpMcp,
            Parameters = [new ToolParameterDefinition { Code = "a", Name = "a" }, new ToolParameterDefinition { Code = "a", Name = "b" }],
            Setting = new HttpMcpToolSetting { Name = "x", Endpoint = "https://example.com" },
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("参数编码不能重复", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Create_CodeUniqueAcrossTenant_NameUniqueWithinPackage()
    {
        var client = await host.CreateClientAsync();
        var packageId = await CreatePackageAsync(client, "uniq-pkg-1");
        var otherPackageId = await CreatePackageAsync(client, "uniq-pkg-2");
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync(BaseUrl, ValidHttpTool(packageId, "uniq-code", "同名"))).StatusCode);

        var byCode = await client.PostAsJsonAsync(BaseUrl, ValidHttpTool(otherPackageId, "uniq-code", "别的名字"));
        Assert.Equal(HttpStatusCode.BadRequest, byCode.StatusCode);
        Assert.Contains("编码", await byCode.Content.ReadAsStringAsync());

        var byName = await client.PostAsJsonAsync(BaseUrl, ValidHttpTool(packageId, "other-code", "同名"));
        Assert.Equal(HttpStatusCode.BadRequest, byName.StatusCode);
        Assert.Contains("同名", await byName.Content.ReadAsStringAsync());

        var sameNameOtherPackage = await client.PostAsJsonAsync(BaseUrl, ValidHttpTool(otherPackageId, "other-code-2", "同名"));
        Assert.Equal(HttpStatusCode.OK, sameNameOtherPackage.StatusCode);
    }

    [Fact]
    public async Task Update_ChangeType_Returns400Text()
    {
        var client = await host.CreateClientAsync();
        var packageId = await CreatePackageAsync(client, "type-pkg");
        var id = (await (await client.PostAsJsonAsync(BaseUrl, ValidHttpTool(packageId, "type-tool", "类型"))).Content.ReadFromJsonAsync<string>())!;

        var response = await client.PutAsJsonAsync($"{BaseUrl}/{id}", new UpdateToolDto
        {
            Type = ToolType.StdioMcp,
            Name = "类型",
            Setting = new StdioMcpToolSetting { Name = "x", Command = "npx" },
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("不可修改", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Create_SkillWithoutUpload_ReturnsProblemDetails()
    {
        var client = await host.CreateClientAsync();
        var packageId = await CreatePackageAsync(client, "skill-pkg-empty");

        var response = await client.PostAsJsonAsync(BaseUrl, new CreateToolDto
        {
            ToolPackageId = long.Parse(packageId),
            Code = "skill-empty",
            Name = "没上传",
            Type = ToolType.Skill,
            Setting = new SkillToolSetting(),
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("请先上传", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Skill_Upload_CreateTool_ReplaceAndDeleteDirectories()
    {
        var client = await host.CreateClientAsync();
        var packageId = await CreatePackageAsync(client, "skill-pkg");

        var uploaded = await UploadAsync(client, packageId, "skill-001", Zip(("my-skill/SKILL.md", "# skill"), ("my-skill/scripts/run.py", "print(1)")));
        Assert.Equal(HttpStatusCode.OK, uploaded.StatusCode);
        var directory = (await uploaded.Content.ReadFromJsonAsync<SkillPackageUploadResultDto>())!.Directory;
        Assert.Equal("skills/0/skill-pkg/skill-001", directory);
        Assert.True(File.Exists(Path.Combine(host.PhysicalSkillDirectory(directory), "SKILL.md")));
        Assert.False(Directory.Exists(Path.Combine(host.SkillRoot, ".staging")));

        var created = await client.PostAsJsonAsync(BaseUrl, new CreateToolDto
        {
            ToolPackageId = long.Parse(packageId),
            Code = "skill-001",
            Name = "技能一",
            Type = ToolType.Skill,
            Setting = new SkillToolSetting { Directory = directory },
        });
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        var id = (await created.Content.ReadFromJsonAsync<string>())!;

        var occupied = await UploadAsync(client, packageId, "skill-001", Zip(("SKILL.md", "# x")));
        Assert.Equal(HttpStatusCode.BadRequest, occupied.StatusCode);
        Assert.Contains("占用", await occupied.Content.ReadAsStringAsync());

        var reuploadSameCode = await UploadAsync(client, packageId, "skill-001", Zip(("SKILL.md", "# replaced")), excludeToolId: long.Parse(id));
        Assert.Equal(HttpStatusCode.OK, reuploadSameCode.StatusCode);
        Assert.Equal("# replaced", File.ReadAllText(Path.Combine(host.PhysicalSkillDirectory(directory), "SKILL.md")));

        var replaced = await UploadAsync(client, packageId, "skill-002", Zip(("SKILL.md", "# v2")), excludeToolId: long.Parse(id));
        Assert.Equal(HttpStatusCode.OK, replaced.StatusCode);
        var newDirectory = (await replaced.Content.ReadFromJsonAsync<SkillPackageUploadResultDto>())!.Directory;

        var updated = await client.PutAsJsonAsync($"{BaseUrl}/{id}", new UpdateToolDto
        {
            Type = ToolType.Skill,
            Name = "技能一",
            Setting = new SkillToolSetting { Directory = newDirectory },
        });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        Assert.False(Directory.Exists(host.PhysicalSkillDirectory(directory)));
        Assert.True(File.Exists(Path.Combine(host.PhysicalSkillDirectory(newDirectory), "SKILL.md")));

        var deleted = await client.DeleteAsync($"{BaseUrl}/{id}");
        Assert.Equal(HttpStatusCode.OK, deleted.StatusCode);
        Assert.False(Directory.Exists(host.PhysicalSkillDirectory(newDirectory)));
    }

    [Fact]
    public async Task Update_SkillWithEscapingDirectory_Returns400()
    {
        var client = await host.CreateClientAsync();
        var packageId = await CreatePackageAsync(client, "escape-pkg");
        var uploaded = await UploadAsync(client, packageId, "escape-tool", Zip(("SKILL.md", "# x")));
        var directory = (await uploaded.Content.ReadFromJsonAsync<SkillPackageUploadResultDto>())!.Directory;
        var created = await client.PostAsJsonAsync(BaseUrl, new CreateToolDto
        {
            ToolPackageId = long.Parse(packageId),
            Code = "escape-tool",
            Name = "目录逃逸",
            Type = ToolType.Skill,
            Setting = new SkillToolSetting { Directory = directory },
        });
        var id = (await created.Content.ReadFromJsonAsync<string>())!;

        var escaping = "skills/0/escape-pkg/../../escape-out";
        var response = await client.PutAsJsonAsync($"{BaseUrl}/{id}", new UpdateToolDto
        {
            Type = ToolType.Skill,
            Name = "目录逃逸",
            Setting = new SkillToolSetting { Directory = escaping },
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("技能目录不合法", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Upload_InvalidZip_Returns400()
    {
        var client = await host.CreateClientAsync();
        var packageId = await CreatePackageAsync(client, "bad-pkg");

        var noSkillFile = await UploadAsync(client, packageId, "bad-1", Zip(("README.md", "x")));
        Assert.Equal(HttpStatusCode.BadRequest, noSkillFile.StatusCode);
        Assert.Contains("SKILL.md", await noSkillFile.Content.ReadAsStringAsync());
        Assert.False(Directory.Exists(Path.Combine(host.SkillRoot, "0", "bad-pkg", "bad-1")));

        var twoDirs = await UploadAsync(client, packageId, "bad-2", Zip(("a/SKILL.md", "x"), ("b/SKILL.md", "y")));
        Assert.Equal(HttpStatusCode.BadRequest, twoDirs.StatusCode);

        var badCode = await UploadAsync(client, packageId, "bad/../code", Zip(("SKILL.md", "x")));
        Assert.Equal(HttpStatusCode.BadRequest, badCode.StatusCode);

        var missingPackage = await UploadAsync(client, "999", "bad-4", Zip(("SKILL.md", "x")));
        Assert.Equal(HttpStatusCode.BadRequest, missingPackage.StatusCode);
        Assert.Contains("工具包不存在", await missingPackage.Content.ReadAsStringAsync());
    }

    private static CreateToolDto ValidHttpTool(string packageId, string code, string name) => new()
    {
        ToolPackageId = long.Parse(packageId),
        Code = code,
        Name = name,
        Type = ToolType.HttpMcp,
        Setting = new HttpMcpToolSetting { Name = "mcp", Endpoint = "https://example.com/mcp" },
    };

    private static async Task<string> CreatePackageAsync(HttpClient client, string code)
    {
        var created = await client.PostAsJsonAsync("/api/v1/ToolPackages", new CreateToolPackageDto { Code = code, Name = code });
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        return (await created.Content.ReadFromJsonAsync<string>())!;
    }

    private static async Task<HttpResponseMessage> UploadAsync(HttpClient client, string packageId, string toolCode, byte[] zip, long? excludeToolId = null)
    {
        using var content = new MultipartFormDataContent();
        content.Add(new ByteArrayContent(zip), "file", "skill.zip");
        var url = $"{BaseUrl}/UploadSkillPackage?toolPackageId={packageId}&toolCode={Uri.EscapeDataString(toolCode)}";
        if (excludeToolId is not null)
        {
            url += $"&excludeToolId={excludeToolId}";
        }
        return await client.PostAsync(url, content);
    }

    private static byte[] Zip(params (string Path, string Content)[] entries)
    {
        using var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (path, content) in entries)
            {
                var entry = archive.CreateEntry(path);
                using var writer = new StreamWriter(entry.Open(), Encoding.UTF8);
                writer.Write(content);
            }
        }
        return stream.ToArray();
    }
}
