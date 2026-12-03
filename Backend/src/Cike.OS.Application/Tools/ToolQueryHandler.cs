using Cike.OS.Application.Tools.Queries;

namespace Cike.OS.Application.Tools;

public class ToolQueryHandler(IReadOnlyRepository<Tool, long> tools)
{
    [LocalEventHandler]
    public async Task GetListAsync(GetToolListQuery query, CancellationToken ct = default)
    {
        using (tools.BeginAsNoTracking())
        {
            var list = await tools.GetListAsync(x => x.ToolPackageId == query.ToolPackageId, "Name asc", ct);
            var items = list.Adapt<List<ToolItemDto>>();

            for (var i = 0; i < items.Count; i++)
            {
                items[i].ParameterCount = list[i].Parameters.Count;
            }

            query.Result = items;
        }
    }

    [LocalEventHandler]
    public async Task GetDetailAsync(GetToolDetailQuery query, CancellationToken ct = default)
    {
        using (tools.BeginAsNoTracking())
        {
            var tool = await tools.FindAsync(query.Id, ct);
            if (tool is null)
            {
                return;
            }

            query.Result = tool.Adapt<ToolDetailDto>();
        }
    }
}
