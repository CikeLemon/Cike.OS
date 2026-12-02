namespace Cike.OS.Memory;

/// <summary>结构化提取的单条变更：操作与类型都用字符串接收，由提取器容错解析。</summary>
public sealed record MemoryExtractionChange
{
    public string Operation { get; set; } = string.Empty;

    public string Type { get; set; } = string.Empty;

    public string Content { get; set; } = string.Empty;

    public long? ExistingId { get; set; }
}
