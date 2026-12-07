using Cike.OS.Application.Contracts.ModelProviders.Dtos;

namespace Cike.OS.Application.ModelProviders.Queries;

/// <summary>对话页选择模型用的全部候选。</summary>
public record GetModelOptionListQuery : Query<List<ModelOptionItemDto>>;