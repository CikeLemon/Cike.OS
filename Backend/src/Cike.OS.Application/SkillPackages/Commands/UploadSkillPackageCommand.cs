using Cike.Cqrs.Commands;

namespace Cike.OS.Application.SkillPackages.Commands;

/// <summary>
/// 上传技能包 zip；目录按「工具包编码/工具编码」存储，上传时由客户端带入两个编码。
/// </summary>
public record UploadSkillPackageCommand(Stream Content, string ToolPackageCode, string ToolCode) : Command
{
    public string? Directory { get; set; }
}
