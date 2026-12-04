namespace Cike.OS.Application.Contracts.UserTools.Dtos;

/// <summary>当前用户已启用、可直接进入对话的一个工具：工具定义 + 用户填写的参数值。</summary>
public class EnabledToolItemDto
{
    public long ToolId { get; set; }

    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public ToolType Type { get; set; }

    public string Description { get; set; } = string.Empty;

    public ToolSetting Setting { get; set; } = null!;

    public List<ToolParameterDefinition> Parameters { get; set; } = [];

    public Dictionary<string, string> Values { get; set; } = [];
}
