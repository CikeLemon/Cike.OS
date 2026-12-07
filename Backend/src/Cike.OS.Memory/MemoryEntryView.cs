using Cike.OS.Domain.Shared.Enums;

namespace Cike.OS.Memory;

/// <summary>记忆条目在读写侧的形状：只带进入上下文与排序需要的字段，不依赖领域实体。</summary>
public sealed record MemoryEntryView(
    long Id,
    MemoryType Type,
    string Content,
    int Importance,
    MemoryEntryStatus Status,
    bool IsPinned,
    DateTime? LastUsedAt,
    DateTime CreatedAt);