namespace Cike.OS.Domain.Entities;

/// <summary>
/// Agent 工具配置（Agent 聚合内的子实体）：Agent 对某个已绑定工具的参数取值设定。
/// 值是「参数 code → 取值」快照，运行时按工具此刻的参数定义解析；必填缺值的工具不挂载。
/// 走 <see cref="Create"/> 构造，加进哪个 Agent 由 <see cref="AgentEntity"/> 决定；同步即替换，已存在的条目只换值。
/// </summary>
public class AgentToolConfiguration : FullAuditedEntity<long>, IMultiTenant
{
    public long TenantId { get; set; }

    /// <summary>所属的 Agent。</summary>
    public long AgentId { get; private set; }

    public long ToolId { get; private set; }

    /// <summary>参数 code → 取值；json 列，更新时整体替换。</summary>
    public Dictionary<string, string> Values { get; private set; } = [];

    private AgentToolConfiguration()
    {
    }

    public static AgentToolConfiguration Create(long toolId, Dictionary<string, string> values)
    {
        return new AgentToolConfiguration
        {
            ToolId = toolId,
            Values = values,
        };
    }

    /// <summary>同步时已存在的条目换值（整体替换，让 EF 察觉 json 列变化）。</summary>
    public void UpdateValues(Dictionary<string, string> values)
    {
        Values = values;
    }
}
