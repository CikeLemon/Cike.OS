namespace Cike.OS.Application.Contracts.ModelProviders.Dtos;

public interface IModelProviderConnection
{
    ModelProviderProtocol Protocol { get; set; }

    string BaseUrl { get; set; }

    string ApiKey { get; set; }

    ModelProviderSetting Setting { get; set; }
}
