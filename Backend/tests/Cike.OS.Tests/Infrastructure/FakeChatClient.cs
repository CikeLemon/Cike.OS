using Microsoft.Extensions.AI;

namespace Cike.OS.Tests.Infrastructure;

/// <summary>按脚本返回固定文本的假 <see cref="IChatClient"/>，用于记忆提取的结构化输出用例。</summary>
public sealed class FakeChatClient(string responseText) : IChatClient
{
    public Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
        Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, responseText)));

    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public object? GetService(Type serviceType, object? key = null) => null;

    public void Dispose()
    {
    }
}
