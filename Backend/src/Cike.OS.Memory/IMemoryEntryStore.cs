namespace Cike.OS.Memory;

/// <summary>
/// 记忆条目的读侧：给运行时的上下文提供者取常驻块用。实现在 Application 层（关系库），
/// 运行时只依赖这个接口，不碰仓储。
/// </summary>
public interface IMemoryEntryStore
{
    /// <summary>取该作用域下「偏好 / 纠正」类条目，按更新时间倒序，最多 maxCount 条（含全体共享的条目）。</summary>
    Task<List<MemorySnapshot>> GetResidentAsync(MemoryScope scope, int maxCount, CancellationToken cancellationToken = default);
}
