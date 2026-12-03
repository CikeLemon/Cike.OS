namespace Cike.OS.Application.ToolPackages.Queries;

public record GetToolPackagePagedListQuery(string? Keyword, PagedAndSortedResultRequest Paging) : Query<PagedResultDto<ToolPackageItemDto>>;
