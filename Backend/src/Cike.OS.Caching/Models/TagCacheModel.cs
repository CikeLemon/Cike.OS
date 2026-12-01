namespace Cike.OS.Caching.Models;

public class TagCacheModel : FullAuditedEntityDto<long>, IMultiTenant
{
    public long TenantId { get; set; }

    public string Key { get; set; } = null!;

    public string Name { get; set; } = null!;
}
