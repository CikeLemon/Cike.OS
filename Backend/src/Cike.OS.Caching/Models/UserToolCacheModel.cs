namespace Cike.OS.Caching.Models;

public class UserToolCacheModel : AuditedEntityDto<long>, IMultiTenant
{
    public long TenantId { get; set; }

    public string UserId { get; set; } = null!;

    public long UserToolPackageId { get; set; }

    public long ToolId { get; set; }

    public bool Enabled { get; set; }

    public Dictionary<string, string> Values { get; set; } = [];
}
