using Cike.OS.Application.ToolPackages.Queries;

namespace Cike.OS.Application.ToolPackages;

public class ToolPackageQueryHandler(
    IReadOnlyRepository<ToolPackage, long> toolPackages,
    IReadOnlyRepository<Tool, long> tools)
{
    [LocalEventHandler]
    public async Task GetPagedListAsync(GetToolPackagePagedListQuery query, CancellationToken ct = default)
    {
        using (toolPackages.BeginAsNoTracking())
        {
            var keyword = query.Keyword;
            var (total, packages) = await toolPackages.GetPagedListAsync(query.Paging,
                x => keyword == null || x.Name.Contains(keyword) || x.Code.Contains(keyword), ct);

            var items = packages.Adapt<List<ToolPackageItemDto>>();
            var packageIds = packages.Select(x => x.Id).ToList();
            var toolCounts = (await tools.ToListAsync(
                    tools.GetQueryable().Where(x => packageIds.Contains(x.ToolPackageId)).Select(x => x.ToolPackageId), ct))
                .GroupBy(x => x)
                .ToDictionary(g => g.Key, g => g.Count());

            for (var i = 0; i < items.Count; i++)
            {
                items[i].ToolCount = toolCounts.GetValueOrDefault(packages[i].Id);
            }

            query.Result = new PagedResultDto<ToolPackageItemDto>(total, items);
        }
    }

    [LocalEventHandler]
    public async Task GetDetailAsync(GetToolPackageDetailQuery query, CancellationToken ct = default)
    {
        using (toolPackages.BeginAsNoTracking())
        {
            var package = await toolPackages.FindAsync(query.Id, ct);
            if (package is null)
            {
                return;
            }

            var dto = package.Adapt<ToolPackageDetailDto>();
            dto.ToolCount = (int)await tools.GetCountAsync(x => x.ToolPackageId == query.Id, ct);
            query.Result = dto;
        }
    }
}
