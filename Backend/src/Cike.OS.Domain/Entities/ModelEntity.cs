namespace Cike.OS.Domain.Entities;

/// <summary>模型提供方下的一个模型，随提供方一起维护。</summary>
public class ModelEntity : FullAuditedEntity<long>, IMultiTenant
{
    public long TenantId { get; set; }

    public long ModelProviderId { get; private set; }

    public string Name { get; private set; } = null!;

    public string Description { get; private set; } = string.Empty;

    /// <summary>模型是否能看图；关闭时对话里不允许发送图片。</summary>
    public bool SupportsImages { get; private set; }

    private ModelEntity()
    {
    }

    public static ModelEntity Create(string name, string? description, bool supportsImages)
    {
        return new ModelEntity
        {
            Name = name,
            Description = description ?? string.Empty,
            SupportsImages = supportsImages,
        };
    }

    internal void Update(string name, string? description, bool supportsImages)
    {
        Name = name;
        Description = description ?? string.Empty;
        SupportsImages = supportsImages;
    }
}
