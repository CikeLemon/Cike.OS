using Cike.Data.Domain.Repositories;
using Cike.Core.DependencyInjection;
using Cike.OS.Domain.Entities;
using Cike.OS.Domain.Shared.Enums;
using Cike.OS.Memory;

namespace Cike.OS.Application.Memories;

/// <summary>
/// 记忆条目读侧：给运行时的上下文提供者取常驻块。取「偏好 / 纠正」类、该用户的与全体共享的条目，按更新时间倒序。
/// 作用域里的租户靠调用方切好（ICurrentTenant），这里不手写 TenantId 条件。
/// </summary>
public sealed class MemoryEntryStore(IReadOnlyRepository<MemoryEntry, long> memoryRepository)
    : IMemoryEntryStore, IScopedDependency
{
    public async Task<List<MemorySnapshot>> GetResidentAsync(MemoryScope scope, int maxCount, CancellationToken cancellationToken = default)
    {
        using var _ = memoryRepository.BeginAsNoTracking();

        var userId = scope.UserId;
        var entries = await memoryRepository.ToListAsync(
            memoryRepository.GetQueryable()
                .Where(x => x.AgentId == scope.AgentId
                    && (x.Type == MemoryType.Feedback || x.Type == MemoryType.User)
                    && (x.UserId == userId || x.UserId == null))
                .OrderByDescending(x => x.UpdatedAt)
                .Take(maxCount),
            cancellationToken);

        return entries
            .Select(x => new MemorySnapshot(x.Id, x.Type, x.Content))
            .ToList();
    }
}
