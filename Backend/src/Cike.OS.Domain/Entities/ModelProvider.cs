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

    public static ModelProvider Create(string name, ModelProviderProtocol protocol, string baseUrl, string apiKey, ModelProviderSetting setting, IEnumerable<ModelEntity> models)
    {
        var provider = new ModelProvider
        {
            Name = name,
            Protocol = protocol,
            BaseUrl = baseUrl,
            ApiKey = apiKey,
            Setting = setting,
        };
        provider.SyncModels(models);
        return provider;
    }

    public void Update(string name, ModelProviderProtocol protocol, string baseUrl, string apiKey, ModelProviderSetting setting, IEnumerable<ModelEntity> models)
    {
        Name = name;
        Protocol = protocol;
        BaseUrl = baseUrl;
        ApiKey = apiKey;
        Setting = setting;
        SyncModels(models);
    }

    private void SyncModels(IEnumerable<ModelEntity> models)
    {
        var incoming = models.ToList();
        var incomingNames = incoming.Select(x => x.Name).ToList();

        if (incomingNames.Distinct().Count() != incomingNames.Count)
        {
            throw new UserFriendlyException("模型名称不能重复。");
        }

        Models.RemoveAll(x => !incomingNames.Contains(x.Name));

        foreach (var model in incoming)
        {
            var existing = Models.FirstOrDefault(x => x.Name == model.Name);
            if (existing is null)
            {
                Models.Add(model);
            }
            else
            {
                existing.Update(model.Name, model.Description, model.SupportsImages);
            }
        }
    }
}
