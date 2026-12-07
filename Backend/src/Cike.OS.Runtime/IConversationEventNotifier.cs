namespace Cike.OS.Runtime;

/// <summary>
/// 推给浏览器的实时通知：处理过程中的文字增量、已保存的消息事件、状态变化、等待确认的工具调用。
/// 通知只经过内存转发，不落库；页面刷新或断线重连后由客户端按序号重新读取已保存的事件。
/// </summary>
public sealed record ConversationNotification(long MessageId, int Sequence, ConversationNotificationType Type, string Json);

public enum ConversationNotificationType
{
    /// <summary>模型正在生成的文字片段，只用于实时显示。</summary>
    Update = 1,
    /// <summary>一条完整消息已保存（内容是事件 DTO 的 JSON）。</summary>
    Event = 2,
    /// <summary>消息状态变化（内容是状态名称）。</summary>
    Status = 3,
}

public interface IConversationEventNotifier
{
    /// <summary>订阅一条消息的通知；先返回已有的通知（从 from 之后），再持续产生新的。</summary>
    IAsyncEnumerable<ConversationNotification> Subscribe(long messageId, int afterSequence, CancellationToken ct = default);

    void Publish(ConversationNotification notification);

    /// <summary>消息处理结束后清掉它缓存的通知。</summary>
    void Complete(long messageId);
}
