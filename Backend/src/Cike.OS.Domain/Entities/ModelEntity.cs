namespace Cike.OS.Domain.Entities;

public class ModelEntity : FullAuditedEntity<long>, IMultiTenant
{
    public long TenantId { get; set; }

    public long ModelProviderId { get; private set; }

    public string Name { get; private set; } = null!;

    public string Description { get; private set; } = string.Empty;

    private ModelEntity()
    {
    }

    public static ModelEntity Create(string name, string? description)
    {
        return new ModelEntity
        {
            Name = name,
            Description = description ?? string.Empty,
        };
    }

    internal void Update(string name, string? description)
    {
        Name = name;
        Description = description ?? string.Empty;
    }
}
