using Cike.OS.Domain.Entities;

namespace Cike.OS.Runtime;

/// <summary>
/// 一次处理过程在内存里的状态：这条消息已经保存的事件。
/// 事件本身的真相在数据库，这里只是让同一次处理过程里不重复保存用户输入。
/// </summary>
internal sealed class ConversationRunState(long messageId, IReadOnlyList<ConversationMessageEvent> existing)
{
    public long MessageId { get; } = messageId;

    public List<ConversationMessageEvent> Stored { get; } = [.. existing];
}
