namespace Cike.OS.Application.Contracts.Agents.Dtos;

/// <summary>Agent 详情里的一条工具配置（聚合内子实体）：某个已绑定工具的参数取值，编辑表单按它回填。</summary>
public class AgentToolConfigurationItemDto
{
    public long ToolId { get; set; }

    public Dictionary<string, string> Values { get; set; } = [];
}
