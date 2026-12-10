namespace Cike.OS.Application.Contracts.ModelProviders.Dtos;

/// <summary>对话页选择模型用的单个模型条目，挂在模型提供方组下。</summary>
public class ModelOptionItemDto
{
    public string Name { get; set; } = string.Empty;

    public bool SupportsImages { get; set; }
}
