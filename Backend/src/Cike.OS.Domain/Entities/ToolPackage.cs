namespace Cike.OS.Domain.Entities;

public class ToolPackage : FullAuditedAggregateRoot<long>, IMultiTenant
{
    public long TenantId { get; set; }

    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public string Description { get; private set; } = string.Empty;

    public string Icon { get; private set; } = string.Empty;

    private ToolPackage()
    {
    }

    public static ToolPackage Create(string code, string name, string description, string icon)
    {
        return new ToolPackage
        {
            Code = code,
            Name = name,
            Description = description,
            Icon = icon,
        };
    }

    public void Update(string name, string description, string icon)
    {
        Name = name;
        Description = description;
        Icon = icon;
    }
}
