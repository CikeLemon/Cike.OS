namespace Cike.OS.Caching.Models;

public class ToolCacheModel : AuditedEntityDto<long>, IMultiTenant
{
    public long TenantId { get; set; }

    public string Code { get; set; } = null!;

    public string Name { get; set; } = null!;

    public string Description { get; set; } = string.Empty;

    public ToolType Type { get; set; }

    public long ToolPackageId { get; set; }

    public List<ToolParameterDefinition> Parameters { get; set; } = [];

    public ToolSetting Setting { get; set; } = null!;

    public bool RequiresApproval { get; set; }
}
