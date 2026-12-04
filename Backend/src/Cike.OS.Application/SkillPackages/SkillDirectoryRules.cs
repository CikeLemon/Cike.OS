namespace Cike.OS.Application.SkillPackages;

public static class SkillDirectoryRules
{
    private const int SegmentCount = 4;

    public static bool IsValid(string? directory)
    {
        if (string.IsNullOrWhiteSpace(directory))
        {
            return false;
        }

        var segments = directory.Split('/', StringSplitOptions.RemoveEmptyEntries);
        return segments.Length >= SegmentCount
            && segments.All(segment => segment != "." && segment != ".." && segment.IndexOfAny(Path.GetInvalidFileNameChars()) < 0);
    }
}
