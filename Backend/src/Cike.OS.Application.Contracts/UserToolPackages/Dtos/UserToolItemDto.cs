namespace Cike.OS.Application.Contracts.UserToolPackages.Dtos;

/// <summary>详情内嵌的「我的一个工具」条目。启用 / 改参数按 <see cref="ToolId"/> 走（一个用户对一个工具最多一条记录）。</summary>
public class UserToolItemDto
{
    public long ToolId { get; set; }

    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public ToolType Type { get; set; }

    public string Description { get; set; } = string.Empty;

    public bool Enabled { get; set; }

    public List<ToolParameterDefinition> Parameters { get; set; } = [];

    public Dictionary<string, string> Values { get; set; } = [];
}
