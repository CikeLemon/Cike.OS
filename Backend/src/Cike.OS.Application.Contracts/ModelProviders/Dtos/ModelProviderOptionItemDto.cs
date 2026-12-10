namespace Cike.OS.Application.Contracts.ModelProviders.Dtos;

/// <summary>对话页选择模型用的候选：一个模型提供方一组，组内挂它的模型。</summary>
public class ModelProviderOptionItemDto
{
    public long Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public ModelProviderProtocol Protocol { get; set; }

    public List<ModelOptionItemDto> Models { get; set; } = [];
}
