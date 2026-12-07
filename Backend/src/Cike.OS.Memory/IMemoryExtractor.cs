using Microsoft.Extensions.AI;

namespace Cike.OS.Memory;

/// <summary>抽取：从一轮对话和用户现有记忆中得出要新增、改写、作废哪些条目。</summary>
public interface IMemoryExtractor
{
    Task<List<MemoryChange>> ExtractAsync(
        IReadOnlyList<MemoryEntryView> existing,
        string transcript,
        IChatClient chatClient,
        CancellationToken ct = default);
}