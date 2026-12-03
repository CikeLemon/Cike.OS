namespace Cike.OS.Application.ModelProviders.Queries;

public record GetModelProviderPagedListQuery(string? Keyword, PagedAndSortedResultRequest Paging) : Query<PagedResultDto<ModelProviderItemDto>>;
