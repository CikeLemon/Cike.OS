using Cike.OS.Application.UserTools.Queries;

namespace Cike.OS.Application.UserTools;

public class UserToolQueryHandler(
    IReadOnlyRepository<UserTool, long> userTools,
    IReadOnlyRepository<Tool, long> tools,
    ICurrentUser currentUser)
{
    [LocalEventHandler]
    public async Task GetEnabledListAsync(GetEnabledToolListQuery query, CancellationToken ct = default)
    {
        var userId = currentUser.Id ?? throw new UserFriendlyException("无法识别当前用户。");

        using (userTools.BeginAsNoTracking())
        {
            // 安装记录与用户工具记录同生同灭（卸载与管理员删包都显式级联），所以判定式只需「有记录且已启用」+ 工具本身未被删。
            var states = await userTools.GetListAsync(x => x.UserId == userId && x.Enabled, "Id asc", ct);
            if (states.Count == 0)
            {
                query.Result = [];
                return;
            }

            var toolIds = states.Select(x => x.ToolId).ToList();
            var enabledTools = await tools.GetListAsync(t => toolIds.Contains(t.Id), "Name asc", ct);
            var valuesByToolId = states.ToDictionary(x => x.ToolId, x => x.Values);

            query.Result = enabledTools.Select(tool =>
            {
                var item = tool.Adapt<EnabledToolItemDto>();
                item.ToolId = tool.Id;
                item.Values = valuesByToolId.GetValueOrDefault(tool.Id) ?? [];
                return item;
            }).ToList();
        }
    }
}
