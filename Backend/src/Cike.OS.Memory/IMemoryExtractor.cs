using Microsoft.Extensions.AI;

namespace Cike.OS.Memory;

/// <summary>事实提取协议：从一段新消息里找出值得跨会话记住的内容，与已有条目比对后给出增 / 改 / 删。</summary>
public interface IMemoryExtractor
{
    /// <param name="chatClient">调用方提供的模型客户端（与会话同一个模型）。</param>
    /// <param name="scope">作用域，只用于提示词里的语境。</param>
    /// <param name="messages">本轮区间内的用户 / 助手消息。</param>
    /// <param name="existing">该用户 × Agent 下已有的全部条目。</param>
    Task<List<MemoryChange>> ExtractAsync(
        IChatClient chatClient,
        MemoryScope scope,
        IReadOnlyList<ChatMessage> messages,
        IReadOnlyList<MemorySnapshot> existing,
        CancellationToken cancellationToken = default);
}
