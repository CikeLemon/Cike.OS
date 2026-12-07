namespace Cike.OS.Domain.Shared.Enums;

/// <summary>记忆条目的一次修订做了什么：新增、改写、作废。</summary>
public enum MemoryRevisionAction
{
    Add = 1,
    Update = 2,
    Retire = 3,
}
