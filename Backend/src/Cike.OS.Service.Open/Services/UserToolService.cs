using Cike.AspNetCore.MinimalAPIs;
using Cike.EventBus.Local;
using Cike.OS.Application.Contracts.UserTools.Dtos;
using Cike.OS.Application.UserTools.Commands;
using Cike.OS.Application.UserTools.Queries;

namespace Cike.OS.Service.Open.Services;

/// <summary>当前用户对单个工具的启用状态与参数值。</summary>
[AutoValidation]
public class UserToolService : MinimalApiServiceBase
{
    /// <summary>
    /// id 是平台工具的 Id：一个用户对一个工具最多一条记录，记录不存在时（安装之后新增的工具）由用例创建。
    /// 启用开关与参数保存共用这个端点，body 传该工具的完整状态。
    /// </summary>
    public async Task<Ok> UpdateAsync(
        [FromServices] ILocalEventBus eventBus,
        long id,
        UpdateUserToolDto dto,
        CancellationToken ct = default)
    {
        await eventBus.PublishAsync(new UpdateUserToolCommand(id, dto), ct);
        return TypedResults.Ok();
    }

    /// <summary>当前用户全部已启用的工具，供对话运行时构造可调用工具集。</summary>
    public async Task<Ok<List<EnabledToolItemDto>>> GetEnabledListAsync(
        [FromServices] ILocalEventBus eventBus,
        CancellationToken ct = default)
    {
        var query = new GetEnabledToolListQuery();
        await eventBus.PublishAsync(query, ct);
        return TypedResults.Ok(query.Result!);
    }
}
