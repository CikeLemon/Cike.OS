using Cike.OS.Domain.Shared.Enums;

namespace Cike.OS.Memory;

/// <summary>一条提取结果：Update / Delete 必须指向 existing 里的一条，Add 不带 ExistingId。</summary>
public sealed record MemoryChange(MemoryChangeOperation Operation, MemoryType Type, string Content, long? ExistingId);
