namespace Cike.OS.Memory;

/// <summary>提取出来的变更类型：新增 / 改写已有条目 / 删除已有条目。None 不输出。</summary>
public enum MemoryChangeOperation
{
    Add = 1,
    Update = 2,
    Delete = 3
}
