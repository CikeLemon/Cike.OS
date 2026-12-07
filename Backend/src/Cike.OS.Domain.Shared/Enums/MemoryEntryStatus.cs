namespace Cike.OS.Domain.Shared.Enums;

/// <summary>记忆条目的状态：活跃的会进入模型上下文，沉睡的不进但被检索到后可重新活跃。</summary>
public enum MemoryEntryStatus
{
    Active = 1,
    Sleeping = 2,
}
