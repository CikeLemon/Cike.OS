namespace Cike.OS.Application.Contracts.UserToolPackages.Dtos;

/// <summary>安装弹窗第二步的数据：包信息 + 包内声明了参数的工具（没有参数的工具不出现在这里）。</summary>
public class InstallableToolPackageDetailDto
{
    public long ToolPackageId { get; set; }

    public string Icon { get; set; } = string.Empty;

    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    /// <summary>包内工具总数，用于「将启用 N 个工具」的文案。</summary>
    public int ToolCount { get; set; }

    public List<InstallableToolItemDto> Tools { get; set; } = [];
}
