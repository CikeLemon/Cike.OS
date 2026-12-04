namespace Cike.OS.Application.Contracts.UserToolPackages.Dtos;

/// <summary>安装弹窗第二步里一个待配置的工具。</summary>
public class InstallableToolItemDto
{
    public long ToolId { get; set; }

    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public ToolType Type { get; set; }

    public string Description { get; set; } = string.Empty;

    public List<ToolParameterDefinition> Parameters { get; set; } = [];
}
