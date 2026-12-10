using Cike.OS.Application.Contracts.ModelProviders.Dtos;

namespace Cike.OS.Application.ModelProviders.Queries;

/// <summary>对话页选择模型用的全部候选：按模型提供方分组。</summary>
public record GetModelOptionListQuery : Query<List<ModelProviderOptionItemDto>>;