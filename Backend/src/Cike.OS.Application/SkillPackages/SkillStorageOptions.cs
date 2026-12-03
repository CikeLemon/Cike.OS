namespace Cike.OS.Application.SkillPackages;

public class SkillStorageOptions
{
    public const string SectionName = "SkillStorage";

    public string RootPath { get; set; } = "data/skills";

    public string RootName { get; set; } = "skills";

    public long MaxUploadBytes { get; set; } = 50L * 1024 * 1024;

    public long MaxExpandedBytes { get; set; } = 500L * 1024 * 1024;
}
