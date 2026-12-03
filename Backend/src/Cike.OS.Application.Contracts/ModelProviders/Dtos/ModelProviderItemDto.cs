namespace Cike.OS.Application.Contracts.ModelProviders.Dtos;

public class ModelProviderItemDto : AuditedEntityDto<long>
{
    public string Name { get; set; } = string.Empty;

    public ModelProviderProtocol Protocol { get; set; }

    public string BaseUrl { get; set; } = string.Empty;

    public int ModelCount { get; set; }
}
