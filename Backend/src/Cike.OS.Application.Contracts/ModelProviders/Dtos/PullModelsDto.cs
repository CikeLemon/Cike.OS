namespace Cike.OS.Application.Contracts.ModelProviders.Dtos;

public class PullModelsDto : IModelProviderConnection
{
    public ModelProviderProtocol Protocol { get; set; }

    public string BaseUrl { get; set; } = string.Empty;

    public string ApiKey { get; set; } = string.Empty;

    public ModelProviderSetting Setting { get; set; } = null!;
}
