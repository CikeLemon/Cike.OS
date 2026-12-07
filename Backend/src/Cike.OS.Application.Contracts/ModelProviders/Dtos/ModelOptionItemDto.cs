namespace Cike.OS.Application.Contracts.ModelProviders.Dtos;

/// <summary>对话页选择模型用的候选：模型提供方下的一个模型。</summary>
public class ModelOptionItemDto
{
    public long ModelProviderId { get; set; }

    public string ProviderName { get; set; } = string.Empty;

    public string ModelName { get; set; } = string.Empty;

    public bool SupportsImages { get; set; }
}