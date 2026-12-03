namespace Cike.OS.Application.Tools.Commands;

public record UploadSkillPackageCommand(long ToolPackageId, string ToolCode, long? ExcludeToolId, Stream Stream, long Length) : Command
{
    public string Directory { get; set; } = string.Empty;
}
