namespace Cike.OS.Application.Tools.Queries;

public record GetToolListQuery(long ToolPackageId) : Query<List<ToolItemDto>>;
