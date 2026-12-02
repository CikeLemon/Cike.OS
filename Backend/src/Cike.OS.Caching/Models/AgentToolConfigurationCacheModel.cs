namespace Cike.OS.Caching.Models;

public class AgentToolConfigurationCacheModel : AuditedEntityDto<long>, IMultiTenant
{
    public long TenantId { get; set; }

    /// <summary>所属的 Agent。</summary>
    public long AgentId { get; private set; }

    public long ToolId { get; private set; }

    /// <summary>参数 code → 取值；json 列，更新时整体替换。</summary>
    public Dictionary<string, string> Values { get; private set; } = [];
}
