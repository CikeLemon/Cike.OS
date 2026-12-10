using Cike.OS.Runtime;
using Microsoft.Extensions.Options;

namespace Cike.OS.Application.FileStorages.Internals;

/// <summary>
/// 文件存本地磁盘：{StorageDirectory}/{GUID}，该目录由宿主开放为 /{StorageDirectory} 静态访问。
/// 不分租户。换成对象存储时只替换这个实现，消息里记的相对路径形态不变。
/// </summary>
internal sealed class LocalFileStorage(IOptions<FileStorageOptions> options) : IFileStorage, ISingletonDependency
{
    public async Task<string> SaveAsync(Stream fileStream, CancellationToken cancellationToken = default)
    {
        var relativePath = Guid.NewGuid().ToString("N");
        var root = options.Value.StorageDirectory;
        Directory.CreateDirectory(root);

        await using var target = File.Create(Path.Combine(root, relativePath));
        await fileStream.CopyToAsync(target, cancellationToken);

        return relativePath;
    }

    public Task<string> GetAccessUrlAsync(string relativePath, CancellationToken cancellationToken = default) =>
        Task.FromResult($"{options.Value.AccessDomain.TrimEnd('/')}/{options.Value.StorageDirectory}/{relativePath}");

    public async Task<string> GetTextAsync(string relativePath, CancellationToken cancellationToken = default) =>
        await File.ReadAllTextAsync(ResolveFullPath(relativePath), cancellationToken);

    public async Task<byte[]> GetBytesAsync(string relativePath, CancellationToken cancellationToken = default) =>
        await File.ReadAllBytesAsync(ResolveFullPath(relativePath), cancellationToken);

    public Task DeleteAsync(IReadOnlyCollection<string> relativePaths, CancellationToken cancellationToken = default)
    {
        foreach (var relativePath in relativePaths)
        {
            var fullPath = Path.Combine(options.Value.StorageDirectory, relativePath);
            if (File.Exists(fullPath))
            {
                File.Delete(fullPath);
            }
        }

        return Task.CompletedTask;
    }

    /// <summary>相对路径对应的本地完整路径，并确认它落在存储根目录里；越界或不存在一律报错。</summary>
    private string ResolveFullPath(string relativePath)
    {
        var root = Path.GetFullPath(options.Value.StorageDirectory)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var fullPath = Path.GetFullPath(Path.Combine(options.Value.StorageDirectory, relativePath));
        if (!fullPath.StartsWith(root, StringComparison.Ordinal) || !File.Exists(fullPath))
        {
            throw new UserFriendlyException("文件不存在。");
        }

        return fullPath;
    }
}
