using System.Diagnostics;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.AI;

namespace Cike.OS.Runtime;

/// <summary>
/// 给每次模型调用计时：从发出请求到回复读完为止，结果记到这次处理过程的状态里，随模型回复的事件保存。
/// 它包在最里面，量的只是模型本身的耗时。
/// </summary>
internal sealed class TimingChatClient(IChatClient inner, ConversationRunState state) : DelegatingChatClient(inner)
{
    public override async Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        var stopwatch = Stopwatch.StartNew();
        try
        {
            return await base.GetResponseAsync(messages, options, cancellationToken);
        }
        finally
        {
            state.RecordModelCall(stopwatch.Elapsed);
        }
    }

    public override async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages, ChatOptions? options = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var stopwatch = Stopwatch.StartNew();
        try
        {
            await foreach (var update in base.GetStreamingResponseAsync(messages, options, cancellationToken))
            {
                yield return update;
            }
        }
        finally
        {
            state.RecordModelCall(stopwatch.Elapsed);
        }
    }
}
