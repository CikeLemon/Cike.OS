namespace Cike.OS.Caching.Models;

public class ModelCacheModel : AuditedEntityDto<long>, IMultiTenant
{
    public long TenantId { get; set; }

    public long ModelProviderId { get; set; }

    public string Name { get; set; } = null!;

    public string Description { get; set; } = string.Empty;

    /// <summary>模型是否能看图；关闭时对话里不允许发送图片。</summary>
    public bool SupportsImages { get; set; }
}
