namespace Cike.OS.Caching.Models;

public class ToolCacheModel : AuditedEntityDto<long>, IMultiTenant
{
    public long TenantId { get; set; }

    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public string Description { get; private set; } = string.Empty;

    public ToolType Type { get; private set; }

    public long ToolPackageId { get; private set; }

    public List<ToolParameterDefinition> Parameters { get; private set; } = [];

    public ToolSetting Setting { get; private set; } = null!;

    public bool RequiresApproval { get; private set; }
}
