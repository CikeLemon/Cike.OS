namespace Cike.OS.Caching.Models;

public class UserToolCacheModel : AuditedEntityDto<long>, IMultiTenant
{
    public long TenantId { get; set; }

    public string UserId { get; private set; } = null!;

    public long UserToolPackageId { get; private set; }

    public long ToolId { get; private set; }

    public bool Enabled { get; private set; }

    public Dictionary<string, string> Values { get; private set; } = [];
}
