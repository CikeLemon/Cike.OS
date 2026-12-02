using Cike.OS.Domain.Shared.Enums;

namespace Cike.OS.Memory;

/// <summary>提取用的一条已有记忆条目快照：只带比对需要的字段。</summary>
public sealed record MemorySnapshot(long Id, MemoryType Type, string Content);
