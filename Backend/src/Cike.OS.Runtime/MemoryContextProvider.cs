using Cike.OS.Memory;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace Cike.OS.Runtime;

/// <summary>
/// 每一轮把记忆放进上下文：置顶与活跃的记忆按激活度取前若干条，再按用户这句话检索出相关的记忆。
/// 一次处理过程中可能调用多次模型，记忆只在第一次调用时取一次。
/// </summary>
internal sealed class MemoryContextProvider(
    string userId,
    string query,
    IMemoryEntryStore entryStore,
    IMemoryRecall recall,
    int residentLimit,
    int topK,
    DateTime now,
    ILogger logger) : AIContextProvider(null, null)
{
    private string? _block;
    private bool _loaded;

    protected override async ValueTask<AIContext> ProvideAIContextAsync(InvokingContext context, CancellationToken cancellationToken = default)
    {
        if (!_loaded)
        {
            _block = await BuildAsync(cancellationToken);
            _loaded = true;
        }

        return new AIContext { Instructions = _block };
    }

    private async Task<string?> BuildAsync(CancellationToken ct)
    {
        var active = await entryStore.GetActiveAsync(userId, ct);
        var (resident, toSleep) = MemoryActivation.SelectResident(active, residentLimit, now);

        List<MemoryEntryView> recalled = [];
        if (!string.IsNullOrWhiteSpace(query))
        {
            try
            {
                // 按内容召回只是锦上添花：向量服务不可用时，这一轮只带上常驻的记忆，回复照常进行
                recalled = await recall.RecallAsync(userId, query, topK, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "按内容召回记忆失败，这一轮只带上常驻的记忆。");
            }
        }

        var used = resident.Select(x => x.Id).Concat(recalled.Select(x => x.Id)).Distinct().ToList();
        await entryStore.MarkUsedAsync(used, now, toSleep, ct);

        return MemoryActivation.BuildBlock(resident.Concat(recalled).DistinctBy(x => x.Id).ToList());
    }
}
