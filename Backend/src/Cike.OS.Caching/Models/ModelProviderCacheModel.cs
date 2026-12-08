namespace Cike.OS.Caching.Models;

public class ModelProviderCacheModel : AuditedEntityDto<long>, IMultiTenant
{
    public long TenantId { get; set; }

    public string Name { get; set; } = null!;

    public ModelProviderProtocol Protocol { get; set; }

    public string BaseUrl { get; set; } = null!;

    public string ApiKey { get; set; } = null!;

    public ModelProviderSetting Setting { get; set; } = null!;

    public List<ModelCacheModel> Models { get; set; } = [];
}
