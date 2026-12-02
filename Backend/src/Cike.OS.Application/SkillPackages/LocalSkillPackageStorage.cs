using Cike.Core.DependencyInjection;
using Cike.Core.Exceptions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.IO.Compression;
using System.Text;

namespace Cike.OS.Application.SkillPackages;

/// <summary>
/// 本地磁盘技能包存储：zip 解压到 <c>{RootPath}/{tenantId}/{toolPackageCode}/{toolCode}</c>，
/// 目录第一层就是 SKILL.md（整个 skill 目录打包上传的会剥掉外层目录）。
/// 先解压到临时目录再整体移动，任一校验失败不留残留；同编码重传覆盖原目录。
/// 解压前校验 SKILL.md 的前置元数据（name / description 必填且格式合法，Agent Skills 开放规范），不合法的包不落盘。
/// </summary>
public class LocalSkillPackageStorage : ISkillPackageStorage, ITransientDependency
{
    private readonly SkillStorageOptions _options;
    private readonly ILogger<LocalSkillPackageStorage> _logger;

    public LocalSkillPackageStorage(IOptions<SkillStorageOptions> options, ILogger<LocalSkillPackageStorage> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    public async Task<string> SaveAsync(Stream zipContent, long tenantId, string toolPackageCode, string toolCode, CancellationToken cancellationToken = default)
    {
        var rootPath = Path.GetFullPath(_options.RootPath);
        Directory.CreateDirectory(rootPath);

        var tenantRoot = Path.Combine(rootPath, tenantId.ToString());
        var finalDirectory = Path.GetFullPath(Path.Combine(tenantRoot, toolPackageCode, toolCode));
        // 编码直接当目录名：拼出来必须正好是租户目录下的两级，含分隔符 / .. / 非法文件名字符的编码会写到别的位置
        if (!string.Equals(Path.GetDirectoryName(Path.GetDirectoryName(finalDirectory)), tenantRoot, StringComparison.Ordinal)
            || toolPackageCode.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0
            || toolCode.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            throw new UserFriendlyException("工具包编码与工具编码必须是合法的目录名（不能为空，不能含路径分隔符或特殊字符）。");
        }

        var tempDirectory = finalDirectory + ".tmp";

        try
        {
            using var archive = OpenArchive(zipContent);
            ValidateExpandedSize(archive);
            var contentPrefix = ResolveContentPrefix(archive);
            SkillMdFrontmatter.Parse(ReadEntry(archive, contentPrefix + _options.EntryFileName));

            Directory.CreateDirectory(tempDirectory);
            await ExtractAsync(archive, contentPrefix, tempDirectory, cancellationToken);

            TryDeleteDirectory(finalDirectory);
            Directory.CreateDirectory(Path.GetDirectoryName(finalDirectory)!);
            Directory.Move(tempDirectory, finalDirectory);
        }
        catch
        {
            TryDeleteDirectory(tempDirectory);
            throw;
        }

        return Path.Combine(_options.RootName, tenantId.ToString(), toolPackageCode, toolCode).Replace('\\', '/');
    }

    public Task DeleteAsync(string directory, long tenantId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var physicalPath = ResolvePhysicalPath(directory, tenantId);
        if (physicalPath == null)
        {
            _logger.LogWarning("Skill package directory is not a valid path of tenant {TenantId} and will not be deleted: {Directory}", tenantId, directory);
            return Task.CompletedTask;
        }

        TryDeleteDirectory(physicalPath);
        return Task.CompletedTask;
    }

    private ZipArchive OpenArchive(Stream zipContent)
    {
        if (zipContent.CanSeek && zipContent.Length > _options.MaxUploadBytes)
        {
            throw new UserFriendlyException($"技能包超过大小上限（{_options.MaxUploadBytes / 1024 / 1024} MB）。");
        }

        try
        {
            return new ZipArchive(zipContent, ZipArchiveMode.Read, leaveOpen: false);
        }
        catch (InvalidDataException)
        {
            throw new UserFriendlyException("技能包不是有效的 zip 压缩包。");
        }
    }

    private void ValidateExpandedSize(ZipArchive archive)
    {
        if (archive.Entries.Count == 0)
        {
            throw new UserFriendlyException("技能包为空。");
        }

        var totalExpanded = 0L;
        foreach (var entry in archive.Entries)
        {
            totalExpanded += entry.Length;
            if (totalExpanded > _options.MaxExpandedBytes)
            {
                throw new UserFriendlyException($"技能包解压后超过大小上限（{_options.MaxExpandedBytes / 1024 / 1024} MB）。");
            }
        }
    }

    /// <summary>
    /// 定位技能内容根：zip 根直接有 SKILL.md 返回 ""；整个 skill 目录打包（只套一层目录）返回 "dir/"，解压时剥掉。
    /// 找不到（含套了两层以上）或出现多个候选都拒绝。
    /// </summary>
    private string ResolveContentPrefix(ZipArchive archive)
    {
        var prefixes = archive.Entries
            .Select(entry => entry.FullName)
            .Where(IsEntryFile)
            .Select(name => name[..^_options.EntryFileName.Length])
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        return prefixes.Count switch
        {
            0 => throw new UserFriendlyException($"技能包根目录必须包含 {_options.EntryFileName}（或只套一层技能目录）。"),
            > 1 => throw new UserFriendlyException("技能包只能包含一个技能目录。"),
            _ => prefixes[0],
        };
    }

    /// <summary>SKILL.md 本身，或 唯一一层目录/SKILL.md</summary>
    private bool IsEntryFile(string fullName)
    {
        if (fullName.Equals(_options.EntryFileName, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return fullName.Count(c => c == '/') == 1
            && fullName.EndsWith("/" + _options.EntryFileName, StringComparison.OrdinalIgnoreCase);
    }

    private static string ReadEntry(ZipArchive archive, string entryName)
    {
        var entry = archive.Entries.First(x => x.FullName.Equals(entryName, StringComparison.OrdinalIgnoreCase));
        using var reader = new StreamReader(entry.Open(), Encoding.UTF8);
        return reader.ReadToEnd();
    }

    private static async Task ExtractAsync(ZipArchive archive, string contentPrefix, string destination, CancellationToken cancellationToken)
    {
        var destinationRoot = Path.GetFullPath(destination)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;

        foreach (var entry in archive.Entries)
        {
            cancellationToken.ThrowIfCancellationRequested();

            // 只解压内容根下的条目，并剥掉内容根前缀
            if (!entry.FullName.StartsWith(contentPrefix, StringComparison.Ordinal))
            {
                continue;
            }

            // zip-slip 防护：规范化后的完整路径必须落在目标目录内
            var fullPath = Path.GetFullPath(Path.Combine(destination, entry.FullName[contentPrefix.Length..]));
            if (!fullPath.StartsWith(destinationRoot, StringComparison.Ordinal) && fullPath != destinationRoot.TrimEnd(Path.DirectorySeparatorChar))
            {
                throw new UserFriendlyException($"技能包包含非法路径：{entry.FullName}");
            }

            if (string.IsNullOrEmpty(entry.Name))
            {
                Directory.CreateDirectory(fullPath);
                continue;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
            await using var source = entry.Open();
            await using var target = File.Create(fullPath);
            await source.CopyToAsync(target, cancellationToken);
        }
    }

    /// <summary>
    /// 把相对目录还原为物理路径；只接受 <c>{RootName}/{tenantId}/{toolPackageCode}/{toolCode}</c> 且租户段与 <paramref name="tenantId"/> 一致，
    /// 根目录、租户目录、工具包目录、跨租户、含 .. 或逃出根目录的一律返回 null（避免删除整根 / 整租户 / 跨租户）。
    /// </summary>
    private string? ResolvePhysicalPath(string directory, long tenantId)
    {
        if (string.IsNullOrWhiteSpace(directory))
        {
            return null;
        }

        var normalized = directory.Replace('\\', '/').TrimStart('/');
        var prefix = _options.RootName.Replace('\\', '/').TrimStart('/').TrimEnd('/') + "/";
        if (!normalized.StartsWith(prefix, StringComparison.Ordinal))
        {
            return null;
        }

        var relative = normalized[prefix.Length..];
        var segments = relative.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length != 3 || relative.Contains("..", StringComparison.Ordinal) || segments[0] != tenantId.ToString())
        {
            return null;
        }

        var rootPath = Path.GetFullPath(_options.RootPath)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var physicalPath = Path.GetFullPath(Path.Combine(rootPath, relative));
        return physicalPath.StartsWith(rootPath, StringComparison.Ordinal) ? physicalPath : null;
    }

    private void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Failed to delete skill package directory: {Path}", path);
        }
    }
}
