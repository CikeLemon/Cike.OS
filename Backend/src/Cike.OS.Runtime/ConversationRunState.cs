using System.Collections.Concurrent;
using Cike.OS.Domain.Entities;

namespace Cike.OS.Runtime;

/// <summary>
/// 一次处理过程在内存里的状态：这条消息已经保存的事件、下一个要用的序号，以及计时的结果。
/// 事件本身的真相在数据库，这里只是让同一次处理过程里追加的事件序号连续、不重复保存输入。
/// </summary>
internal sealed class ConversationRunState(long messageId, IReadOnlyList<ConversationMessageEvent> existing)
{
    public long MessageId { get; } = messageId;

    public List<ConversationMessageEvent> Stored { get; } = [.. existing];

    public int NextSequence => Stored.Count == 0 ? 1 : Stored.Max(x => x.Sequence) + 1;

    private readonly ConcurrentDictionary<string, ConcurrentQueue<int>> _toolDurations = new(StringComparer.Ordinal);

    /// <summary>最近一次模型调用的耗时（毫秒），随这次调用的回复事件保存。</summary>
    public int? LastModelCallDuration { get; private set; }

    public void RecordModelCall(TimeSpan elapsed) => LastModelCallDuration = Milliseconds(elapsed);

    /// <summary>记录一次工具调用的耗时（毫秒）。同一个工具可能被连续调用多次，按调用先后排队。</summary>
    public void RecordToolCall(string name, TimeSpan elapsed) =>
        _toolDurations.GetOrAdd(name, _ => new ConcurrentQueue<int>()).Enqueue(Milliseconds(elapsed));

    /// <summary>某次工具调用的耗时：按调用 Id 找到工具名，取出这个工具最早一次还没对上结果的耗时。</summary>
    public int? TakeToolCallDuration(string callId)
    {
        var name = Stored.SelectMany(x => x.Contents.OfType<Microsoft.Extensions.AI.FunctionCallContent>())
            .FirstOrDefault(x => x.CallId == callId)?.Name;
        return name is not null && _toolDurations.TryGetValue(name, out var queue) && queue.TryDequeue(out var duration)
            ? duration
            : null;
    }

    private static int Milliseconds(TimeSpan elapsed) => (int)Math.Ceiling(elapsed.TotalMilliseconds);
}
