namespace Cike.OS.Application.UserToolPackages.Queries;

public record GetInstallableToolPackagePagedListQuery(string? Keyword, PagedAndSortedResultRequest Paging) : Query<PagedResultDto<InstallableToolPackageItemDto>>;
