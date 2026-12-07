using Cike.Core.DependencyInjection;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;

namespace Cike.OS.Runtime;

/// <summary>
/// 会话文件存本地磁盘：{根目录}/{租户Id}/{随机串}_{原文件名}，该目录由宿主开放为 /files 静态访问。
/// 标记接口自动注册。换成对象存储时只需替换这个实现，消息里记的地址形态不变。
/// </summary>
public sealed class LocalConversationFileStorage(IOptions<RuntimeOptions> options) : IConversationFileStorage, ISingletonDependency
{
    public const string RequestPath = "/files";

    public async Task<StoredConversationFile> SaveAsync(long tenantId, DataContent file, CancellationToken ct = default)
    {
        var name = file.Name is { Length: > 0 } ? Path.GetFileName(file.Name) : "file";
        var extension = Path.GetExtension(name);
        var fileName = $"{Guid.NewGuid():N}{extension}";
        var relative = $"{tenantId}/{fileName}";
        var fullPath = Path.Combine(options.Value.FileStorageRoot, relative);

        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        await File.WriteAllBytesAsync(fullPath, file.Data.ToArray(), ct);

        return new StoredConversationFile(name, file.Data.Length, file.MediaType ?? "application/octet-stream", relative, GetAccessUri(relative));
    }

    public Task DeleteConversationAsync(IReadOnlyCollection<string> storagePaths, CancellationToken ct = default)
    {
        foreach (var path in storagePaths)
        {
            var fullPath = Path.Combine(options.Value.FileStorageRoot, path);
            if (File.Exists(fullPath))
            {
                File.Delete(fullPath);
            }
        }

        return Task.CompletedTask;
    }

    public Uri GetAccessUri(string storagePath) =>
        new($"{options.Value.FilePublicBaseUrl.TrimEnd('/')}{RequestPath}/{storagePath}", UriKind.RelativeOrAbsolute);

    /// <summary>
    /// 访问地址里的路径必须是「/files/租户Id/文件名」：租户 Id 全是数字，文件名里不能再有目录分隔符。
    /// 带域名或相对地址都接受，查询串忽略。
    /// </summary>
    public bool TryParseStoragePath(string uri, out string storagePath)
    {
        storagePath = string.Empty;
        if (string.IsNullOrWhiteSpace(uri))
        {
            return false;
        }

        var path = Uri.TryCreate(uri, UriKind.Absolute, out var absolute) ? absolute.AbsolutePath : uri;
        var marker = RequestPath + "/";
        var index = path.IndexOf(marker, StringComparison.Ordinal);
        if (index < 0)
        {
            return false;
        }

        var relative = path[(index + marker.Length)..];
        var query = relative.IndexOfAny(['?', '#']);
        if (query >= 0)
        {
            relative = relative[..query];
        }

        var separator = relative.IndexOf('/');
        if (separator <= 0 || separator != relative.LastIndexOf('/'))
        {
            return false;
        }

        var tenant = relative[..separator];
        var fileName = relative[(separator + 1)..];
        var shapeValid = tenant.All(char.IsAsciiDigit)
            && fileName.Length > 0 && fileName != "." && fileName != ".."
            && !fileName.Contains('/') && !fileName.Contains('\\') && !fileName.Contains(':');
        if (!shapeValid)
        {
            return false;
        }

        storagePath = relative;
        return true;
    }

    public bool TryGetLocalPath(string storagePath, out string fullPath)
    {
        fullPath = Path.GetFullPath(Path.Combine(options.Value.FileStorageRoot, storagePath));
        var root = Path.GetFullPath(options.Value.FileStorageRoot)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        return fullPath.StartsWith(root, StringComparison.Ordinal);
    }
}
