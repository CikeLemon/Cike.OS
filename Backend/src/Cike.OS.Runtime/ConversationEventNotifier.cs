using System.Collections.Concurrent;
using System.Threading.Channels;
using Cike.Core.DependencyInjection;

namespace Cike.OS.Runtime;

/// <summary>
/// 进程内的通知转发：每条消息一个订阅列表，订阅者各自拿到全部通知。
/// 只在单实例部署下有效；多实例时浏览器的推送请求与处理消息的实例可能不是同一个。
/// </summary>
public sealed class ConversationEventNotifier : IConversationEventNotifier, ISingletonDependency
{
    private readonly ConcurrentDictionary<long, List<Channel<ConversationNotification>>> _subscribers = new();
    private readonly ConcurrentDictionary<long, List<(int Sequence, ConversationNotification Notification)>> _recent = new();
    private readonly ConcurrentDictionary<long, int> _sequences = new();

    /// <summary>本次处理已经结束、不再产生通知的消息。消息重新开始处理（例如用户同意了工具调用）时从中移除。</summary>
    private readonly ConcurrentDictionary<long, byte> _finished = new();

    public async IAsyncEnumerable<ConversationNotification> Subscribe(long messageId, int afterSequence, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken ct = default)
    {
        // 订阅时这次处理可能已经结束（例如页面刷新后）：不再等待，直接结束
        if (_finished.ContainsKey(messageId))
        {
            yield break;
        }

        var channel = Channel.CreateUnbounded<ConversationNotification>();
        var list = _subscribers.GetOrAdd(messageId, _ => []);
        lock (list)
        {
            list.Add(channel);
        }

        try
        {
            // 先补发这条消息已产生的通知里序号靠后的部分，再持续读新的
            List<ConversationNotification> backlog;
            lock (_recent.GetOrAdd(messageId, _ => []))
            {
                backlog = _recent[messageId].Where(x => x.Sequence > afterSequence).Select(x => x.Notification).ToList();
            }

            foreach (var item in backlog)
            {
                channel.Writer.TryWrite(item);
            }

            await foreach (var notification in channel.Reader.ReadAllAsync(ct))
            {
                yield return notification;
            }
        }
        finally
        {
            lock (list)
            {
                list.Remove(channel);
            }
        }
    }

    public void Publish(ConversationNotification notification)
    {
        _finished.TryRemove(notification.MessageId, out _);

        var sequence = _sequences.AddOrUpdate(notification.MessageId, 1, (_, value) => value + 1);
        var stamped = notification with { Sequence = sequence };

        var history = _recent.GetOrAdd(notification.MessageId, _ => []);
        lock (history)
        {
            history.Add((sequence, stamped));
        }

        if (_subscribers.TryGetValue(notification.MessageId, out var list))
        {
            lock (list)
            {
                foreach (var channel in list)
                {
                    channel.Writer.TryWrite(stamped);
                }
            }
        }
    }

    /// <summary>
    /// 本次处理结束：结束所有订阅者的流并清掉这条消息的通知缓存。
    /// 用户同意工具调用后会重新开始处理，那时照常发布通知。
    /// </summary>
    public void Complete(long messageId)
    {
        _recent.TryRemove(messageId, out _);
        _sequences.TryRemove(messageId, out _);
        _finished[messageId] = 0;

        // 这个表只用来让「处理结束后才来订阅」的连接立刻结束，不必永久保留：积得太多就清空，
        // 最坏情况是很久以前的消息被重新订阅时连接不会主动结束，由浏览器关闭。
        if (_finished.Count > 100000)
        {
            _finished.Clear();
            _finished[messageId] = 0;
        }

        if (_subscribers.TryRemove(messageId, out var list))
        {
            lock (list)
            {
                foreach (var channel in list)
                {
                    channel.Writer.TryComplete();
                }
            }
        }
    }
}
