using Cike.OS.Domain.Shared.Enums;
using Cike.OS.Domain.Shared.ValueObjects;

namespace Cike.OS.Application.Contracts.Agents.Dtos;

/// <summary>Agent 表单第二步里可选的一个工具：带参数定义，勾选带参数的工具时行内直接生成字段。</summary>
public class AgentToolOptionItemDto
{
    public long ToolId { get; set; }

    public string Name { get; set; } = null!;

    public ToolType Type { get; set; }

    /// <summary>声明的参数个数。</summary>
    public int ParameterCount { get; set; }

    /// <summary>参数定义（值对象直接作契约）：有参数的工具被勾选时按它生成配置字段。</summary>
    public List<ToolParameterDefinition> Parameters { get; set; } = [];
}
