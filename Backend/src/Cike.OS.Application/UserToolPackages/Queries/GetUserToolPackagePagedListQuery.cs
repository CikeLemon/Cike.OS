namespace Cike.OS.Application.UserToolPackages.Queries;

public record GetUserToolPackagePagedListQuery(string? Keyword, PagedAndSortedResultRequest Paging) : Query<PagedResultDto<UserToolPackageItemDto>>;
