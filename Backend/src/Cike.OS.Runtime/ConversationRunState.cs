using Cike.OS.Domain.Entities;

namespace Cike.OS.Runtime;

/// <summary>
/// 一次处理过程在内存里的状态：这条消息已经保存的事件和下一个要用的序号。
/// 事件本身的真相在数据库，这里只是让同一次处理过程里追加的事件序号连续、不重复保存输入。
/// </summary>
internal sealed class ConversationRunState(long messageId, IReadOnlyList<ConversationMessageEvent> existing)
{
    public long MessageId { get; } = messageId;

    public List<ConversationMessageEvent> Stored { get; } = [.. existing];

    public int NextSequence => Stored.Count == 0 ? 1 : Stored.Max(x => x.Sequence) + 1;
}
