using Cike.Core.DependencyInjection;
using Cike.Data;
using Cike.Data.DataFilters;
using Cike.OS.Domain.Entities;
using Cike.OS.Domain.Shared.Enums;
using Cike.Uow;
using Microsoft.Extensions.DependencyInjection;

namespace Cike.OS.Runtime;

/// <summary>
/// 服务启动时的恢复：上次运行时停在「进行中」的消息不可能再继续，标为失败并写明原因，用户可以重新发送。
/// 「等待确认」的消息保持原状，用户仍可以提交决定，由处理器从头接上。标为宿主服务，自动注册。
/// </summary>
public sealed class ConversationRecoveryService(IServiceProvider serviceProvider, ILogger<ConversationRecoveryService> logger)
    : BackgroundService, ISingletonDependency
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await RecoverAsync(stoppingToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "恢复被中断的对话消息失败。");
        }
    }

    /// <summary>
    /// 把上次运行时停在「进行中」的消息标为失败并写明原因。
    /// 这里不是事件总线的处理过程，没有人替它提交事务：改完必须自己提交。
    /// </summary>
    public async Task RecoverAsync(CancellationToken ct = default)
    {
        using var scope = serviceProvider.CreateScope();
        var messages = scope.ServiceProvider.GetRequiredService<IRepository<ConversationMessage, long>>();

        // 启动时没有请求上下文，也没有租户：关掉租户过滤，处理全部租户里被中断的消息
        using (scope.ServiceProvider.GetRequiredService<IDataFilter<IMultiTenant>>().Disable())
        {
            var stale = await messages.GetListAsync(x => x.Status == ConversationMessageStatus.InProgress, "Id asc", ct);
            foreach (var message in stale)
            {
                message.Fail("服务重启，这次回复被中断，请重新发送。");
            }

            await messages.UpdateManyAsync(stale, cancellationToken: ct);
        }

        await scope.ServiceProvider.GetRequiredService<IUnitOfWork>().CommitAsync();
    }
}
