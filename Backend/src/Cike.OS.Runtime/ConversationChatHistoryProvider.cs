using Cike.OS.Domain.Entities;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

namespace Cike.OS.Runtime;

/// <summary>
/// 会话的历史记录：每次调用模型前提供已有的历史消息，每次调用结束后把新消息追加为事件。
/// 历史消息按「摘要（如果有）+ 摘要之后的消息事件」组成，被取代的助手消息不再出现。
/// </summary>
internal sealed class ConversationChatHistoryProvider(
    IRepository<ConversationMessageEvent, long> events,
    IReadOnlyRepository<ConversationMessage, long> messages,
    Conversation conversation,
    ConversationRunState state,
    Func<ConversationMessageEvent, Task> onStored) : ChatHistoryProvider()
{
    protected override async ValueTask<IEnumerable<ChatMessage>> ProvideChatHistoryAsync(InvokingContext context, CancellationToken cancellationToken = default) =>
        await LoadAsync(cancellationToken);

    /// <summary>取这次调用的历史消息：摘要（如果有）加上摘要之后的消息事件；本条消息自己的事件全部包含。</summary>
    public async Task<List<ChatMessage>> LoadAsync(CancellationToken cancellationToken = default)
    {
        var history = new List<ChatMessage>();

        if (conversation.Summary is { } summary)
        {
            history.Add(new ChatMessage(ChatRole.System, "这是本次会话前面部分的摘要，作为背景参考：" + Environment.NewLine + summary));
        }

        using (messages.BeginAsNoTracking())
        {
            var messageIds = (await messages.ToListAsync(
                messages.GetQueryable()
                    .Where(x => x.ConversationId == conversation.Id && x.SupersededByMessageId == null)
                    .Select(x => x.Id), cancellationToken)).OrderBy(x => x).ToList();
            var after = conversation.SummaryUpToMessageId ?? 0;

            var stored = await events.ToListAsync(
                events.GetQueryable().Where(x => messageIds.Contains(x.ConversationMessageId)), cancellationToken);

            history.AddRange(stored
                .Where(x => x.ConversationMessageId > after || x.ConversationMessageId == state.MessageId)
                .OrderBy(x => x.ConversationMessageId)
                .ThenBy(x => x.Sequence)
                .Select(x => new ChatMessage(x.Role, x.Contents)));
        }

        return history;
    }

    protected override async ValueTask StoreChatHistoryAsync(InvokedContext context, CancellationToken cancellationToken = default)
    {
        foreach (var message in context.RequestMessages.Concat(context.ResponseMessages ?? []))
        {
            // 用户对工具调用的决定不单独记事件：同意还是拒绝，看随后保存的工具结果就知道
            var contents = message.Contents.Select(ToStoredContent).OfType<AIContent>().ToList();
            if (contents.Count == 0 || IsAlreadyStored(message.Role, contents))
            {
                continue;
            }

            var created = ConversationMessageEvent.Create(state.MessageId, state.NextSequence, message.Role, contents, DurationOf(message.Role, contents));
            await events.InsertAsync(created, cancellationToken: cancellationToken);
            state.Stored.Add(created);
            await onStored(created);
        }
    }

    /// <summary>模型回复记这次模型调用的耗时，工具结果记那次工具调用的耗时；用户输入没有耗时。</summary>
    private int? DurationOf(ChatRole role, List<AIContent> contents)
    {
        if (role == ChatRole.Assistant)
        {
            return state.LastModelCallDuration;
        }

        var durations = contents.OfType<FunctionResultContent>().Select(x => state.TakeToolCallDuration(x.CallId)).Where(x => x.HasValue).ToList();
        return durations.Count == 0 ? null : durations.Sum();
    }

    /// <summary>事件里记模型发出的工具调用本身；框架把它包装成的审批请求、用户给出的答复都不进事件。</summary>
    private static AIContent? ToStoredContent(AIContent content) => content switch
    {
        ToolApprovalRequestContent request => request.ToolCall as FunctionCallContent,
        ToolApprovalResponseContent => null,
        _ => content,
    };

    /// <summary>处理开始时用户这一条输入已经作为第一个事件保存过，这里不再重复保存。</summary>
    private bool IsAlreadyStored(ChatRole role, List<AIContent> contents) =>
        state.Stored.Count > 0
        && state.Stored[^1].Role == role
        && state.Stored[^1].Contents.Count == contents.Count
        && state.Stored[^1].Contents.Zip(contents).All(pair => pair.First.ToString() == pair.Second.ToString());
}
