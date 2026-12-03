namespace Cike.OS.Domain.Entities;

public class ModelProvider : FullAuditedAggregateRoot<long>, IMultiTenant
{
    public long TenantId { get; set; }

    public string Name { get; private set; } = null!;

    public ModelProviderProtocol Protocol { get; private set; }

    public string BaseUrl { get; private set; } = null!;

    public string ApiKey { get; private set; } = null!;

    public ModelProviderSetting Setting { get; private set; } = null!;

    public List<ModelEntity> Models { get; private set; } = [];

    private ModelProvider()
    {
    }
}
