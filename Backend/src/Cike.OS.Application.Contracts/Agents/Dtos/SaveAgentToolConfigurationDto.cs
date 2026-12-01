namespace Cike.OS.Application.Contracts.Agents.Dtos;

/// <summary>提交的一条工具配置：某个已绑定工具的参数取值（随 Agent 整体提交，没有独立接口）。</summary>
public class SaveAgentToolConfigurationDto
{
    public long ToolId { get; set; }

    /// <summary>参数 code → 取值；null 与空字典等价。</summary>
    public Dictionary<string, string>? Values { get; set; }
}
