namespace Cike.OS.Application.Contracts.UserToolPackages.Dtos;

/// <summary>安装弹窗第一步的一行：当前用户尚未安装的工具包。</summary>
public class InstallableToolPackageItemDto
{
    public long ToolPackageId { get; set; }

    public string Icon { get; set; } = string.Empty;

    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public int ToolCount { get; set; }
}
