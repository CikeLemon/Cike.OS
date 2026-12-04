namespace Cike.OS.Application.Contracts.UserToolPackages.Dtos;

/// <summary>安装时某个工具的参数值（参数编码 → 值）。</summary>
public class InstallUserToolValuesDto
{
    public long ToolId { get; set; }

    public Dictionary<string, string> Values { get; set; } = [];
}
