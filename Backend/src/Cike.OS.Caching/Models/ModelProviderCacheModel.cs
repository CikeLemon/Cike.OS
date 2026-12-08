namespace Cike.OS.Caching.Models;

public class ModelProviderCacheModel : AuditedEntityDto<long>, IMultiTenant
{
    public long TenantId { get; set; }

    public string Name { get; private set; } = null!;

    public ModelProviderProtocol Protocol { get; private set; }

    public string BaseUrl { get; private set; } = null!;

    public string ApiKey { get; private set; } = null!;

    public ModelProviderSetting Setting { get; private set; } = null!;

    public List<ModelCacheModel> Models { get; private set; } = [];
}
