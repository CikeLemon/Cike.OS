namespace Cike.OS.Application.Contracts.ModelProviders.Dtos;

public interface IModelProviderForm : IModelProviderConnection
{
    string Name { get; set; }

    List<ModelItemDto> Models { get; set; }
}
