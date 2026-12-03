namespace Cike.OS.Domain.Entities;

public class ToolPackage : FullAuditedAggregateRoot<long>, IMultiTenant
{
    public long TenantId { get; set; }

    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public string Description { get; private set; } = string.Empty;

    public string Icon { get; private set; } = string.Empty;

    public ToolPackageStatus Status { get; private set; }

    private ToolPackage()
    {
    }
}
