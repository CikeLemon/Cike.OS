using Cike.OS.Domain.Shared.Enums;

namespace Cike.OS.Memory;

/// <summary>抽取得出的一次变更：新增（Id 为空）、改写或作废（Id 为被改写的条目）。</summary>
public sealed record MemoryChange(MemoryRevisionAction Action, long? Id, MemoryType Type, string Content, int Importance);