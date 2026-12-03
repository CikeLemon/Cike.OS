namespace Cike.OS.Application.Contracts.ModelProviders.Dtos;

public class ModelProviderDetailDto : AuditedEntityDto<long>
{
    public string Name { get; set; } = string.Empty;

    public ModelProviderProtocol Protocol { get; set; }

    public string BaseUrl { get; set; } = string.Empty;

    public string ApiKey { get; set; } = string.Empty;

    public ModelProviderSetting Setting { get; set; } = null!;

    public List<ModelItemDto> Models { get; set; } = [];
}
