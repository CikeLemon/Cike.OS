namespace Cike.OS.Caching.Models
{
    public class UserToolPackageCacheModel : AuditedEntityDto<long>, IMultiTenant
    {
        public long TenantId { get; set; }

        public string UserId { get; private set; } = null!;

        public long ToolPackageId { get; private set; }
    }
}
