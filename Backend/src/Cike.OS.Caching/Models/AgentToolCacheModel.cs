namespace Cike.OS.Caching.Models;

public class AgentToolCacheModel : AuditedEntityDto<long>, IMultiTenant
{
    public long TenantId { get; set; }

    /// <summary>所属的 Agent。</summary>
    public long AgentId { get; private set; }

    public AgentToolType Type { get; private set; }

    public long TargetId { get; private set; }
}
