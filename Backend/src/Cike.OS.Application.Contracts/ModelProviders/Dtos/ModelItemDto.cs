namespace Cike.OS.Application.Contracts.ModelProviders.Dtos;

public class ModelItemDto
{
    public string Name { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public bool SupportsImages { get; set; }
}
