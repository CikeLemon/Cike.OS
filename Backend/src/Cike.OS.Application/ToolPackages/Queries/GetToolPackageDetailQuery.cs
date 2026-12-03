namespace Cike.OS.Application.ToolPackages.Queries;

public record GetToolPackageDetailQuery(long Id) : Query<ToolPackageDetailDto>;
