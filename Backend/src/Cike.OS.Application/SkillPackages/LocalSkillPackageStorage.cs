using Cike.OS.Application.Tools;
using Microsoft.Extensions.Options;
using System.IO.Compression;

namespace Cike.OS.Application.SkillPackages;

public class LocalSkillPackageStorage(IOptions<SkillStorageOptions> options) : ISkillPackageStorage, ITransientDependency
{
    private const string SkillFileName = "SKILL.md";
    private const string StagingFolder = ".staging";

    public async Task<string> SaveAsync(long tenantId, string toolPackageCode, string toolCode, Stream zipStream, long length, CancellationToken ct = default)
    {
        ToolCodeRules.EnsureValid(toolPackageCode, "工具包编码");
        ToolCodeRules.EnsureValid(toolCode, "工具编码");

        var settings = options.Value;
        if (length > settings.MaxUploadBytes)
        {
            throw new UserFriendlyException($"技能压缩包不能超过 {settings.MaxUploadBytes / 1024 / 1024} MB。");
        }

        var staging = Path.Combine(settings.RootPath, StagingFolder, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(staging);

        try
        {
            using (var archive = new ZipArchive(zipStream, ZipArchiveMode.Read))
            {
                var entries = archive.Entries.Where(x => !string.IsNullOrEmpty(x.Name)).ToList();

                if (entries.Count == 0)
                {
                    throw new UserFriendlyException("技能压缩包是空的。");
                }

                if (entries.Sum(x => x.Length) > settings.MaxExpandedBytes)
                {
                    throw new UserFriendlyException($"技能压缩包解压后不能超过 {settings.MaxExpandedBytes / 1024 / 1024} MB。");
                }

                foreach (var entry in entries)
                {
                    var destination = Path.GetFullPath(Path.Combine(staging, entry.FullName));
                    var relative = Path.GetRelativePath(staging, destination);
                    if (relative == ".." || relative.StartsWith("..") || Path.IsPathRooted(relative))
                    {
                        throw new UserFriendlyException($"技能压缩包包含非法路径：{entry.FullName}");
                    }

                    Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                    await using var target = File.Create(destination);
                    await using var source = entry.Open();
                    await source.CopyToAsync(target, ct);
                }

                var contentRoot = ResolveContentRoot(staging);
                var directory = Path.Combine(settings.RootPath, tenantId.ToString(), toolPackageCode, toolCode);

                if (Directory.Exists(directory))
                {
                    Directory.Delete(directory, true);
                }

                Directory.CreateDirectory(Path.GetDirectoryName(directory)!);
                Directory.Move(contentRoot, directory);
                return $"{settings.RootName}/{tenantId}/{toolPackageCode}/{toolCode}";
            }
        }
        finally
        {
            if (Directory.Exists(staging))
            {
                Directory.Delete(staging, true);
            }

            var stagingRoot = Path.GetDirectoryName(staging)!;
            if (Directory.Exists(stagingRoot) && Directory.GetFileSystemEntries(stagingRoot).Length == 0)
            {
                Directory.Delete(stagingRoot);
            }
        }
    }

    public Task DeleteAsync(string directory, CancellationToken ct = default)
    {
        var parts = directory.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0 || parts[0] != options.Value.RootName)
        {
            throw new UserFriendlyException("技能目录不在存储根目录下。");
        }

        var physical = Path.Combine(parts.Skip(1).Prepend(options.Value.RootPath).ToArray());
        if (Directory.Exists(physical))
        {
            Directory.Delete(physical, true);
        }

        return Task.CompletedTask;
    }

    private static string ResolveContentRoot(string staging)
    {
        if (File.Exists(Path.Combine(staging, SkillFileName)))
        {
            return staging;
        }

        var directories = Directory.GetDirectories(staging);
        if (directories.Length == 1 && Directory.GetFiles(staging).Length == 0 && File.Exists(Path.Combine(directories[0], SkillFileName)))
        {
            return directories[0];
        }

        throw new UserFriendlyException($"技能压缩包根目录必须包含 {SkillFileName}（或只包含一个带 {SkillFileName} 的技能目录）。");
    }
}
