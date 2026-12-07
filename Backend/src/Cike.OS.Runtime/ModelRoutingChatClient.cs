using Microsoft.Extensions.AI;

namespace Cike.OS.Runtime;

/// <summary>
/// 给不自带模型名称的客户端补上模型名称：调用方没有指定 ModelId 时，用创建时给定的模型。
/// Anthropic 的客户端本身实现了 IChatClient，但模型是每次调用时通过 ModelId 指定的。
/// </summary>
internal sealed class ModelRoutingChatClient(IChatClient inner, string modelName) : DelegatingChatClient(inner)
{
    public override Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
        base.GetResponseAsync(messages, WithModel(options), cancellationToken);

    public override IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
        base.GetStreamingResponseAsync(messages, WithModel(options), cancellationToken);

    private ChatOptions WithModel(ChatOptions? options)
    {
        if (options?.ModelId is not null)
        {
            return options;
        }

        var clone = options?.Clone() ?? new ChatOptions();
        clone.ModelId = modelName;
        return clone;
    }
}
