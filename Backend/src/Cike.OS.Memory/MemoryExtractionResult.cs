namespace Cike.OS.Memory;

/// <summary>结构化提取的响应形状：变更列表，可能为空。</summary>
public sealed record MemoryExtractionResult
{
    public List<MemoryExtractionChange> Changes { get; set; } = [];
}
