namespace Cike.OS.Caching.Models;

public class ModelCacheModel : AuditedEntityDto<long>, IMultiTenant
{
    public long TenantId { get; set; }

    public long ModelProviderId { get; private set; }

    public string Name { get; private set; } = null!;

    public string Description { get; private set; } = string.Empty;

    /// <summary>模型是否能看图；关闭时对话里不允许发送图片。</summary>
    public bool SupportsImages { get; private set; }
}
