using Cike.Core.DependencyInjection;
using Cike.OS.Domain.Entities;

namespace Cike.OS.Runtime;

/// <summary>取某个用户当前启用的工具及其参数值。</summary>
public interface IEnabledToolLoader
{
    Task<List<EnabledTool>> LoadAsync(string userId, CancellationToken ct = default);
}

public sealed class EnabledToolLoader(
    IReadOnlyRepository<UserTool, long> userTools,
    IReadOnlyRepository<Tool, long> tools) : IEnabledToolLoader, IScopedDependency
{
    public async Task<List<EnabledTool>> LoadAsync(string userId, CancellationToken ct = default)
    {
        var enabled = await userTools.ToListAsync(userTools.GetQueryable().Where(x => x.UserId == userId && x.Enabled), ct);
        var toolIds = enabled.Select(x => x.ToolId).Distinct().ToList();

        var list = await tools.ToListAsync(tools.GetQueryable().Where(x => toolIds.Contains(x.Id)), ct);
        return list.Select(tool =>
        {
            var userTool = enabled.First(x => x.ToolId == tool.Id);
            return new EnabledTool(tool, true, userTool.Values);
        }).ToList();
    }
}
