using Microsoft.Extensions.AI;

namespace Cike.OS.Domain.Entities;

/// <summary>
/// 轮次（独立聚合根）：用户发送一条消息所触发的一次 Agent 运行；轮次消息是它的子实体。
/// 创建时记录本轮用的模型与思考强度（重新生成沿用）；状态只能从进行中走向完成 / 失败 / 已取消。
/// 创建走 <see cref="Create"/>；单字段规则在 FluentValidation，这里只断言状态转换与配对完整这两类聚合内规则。
/// </summary>
public class ConversationMessage : FullAuditedAggregateRoot<long>, IMultiTenant
{
    public long TenantId { get; set; }

    public long ConversationId { get; private set; }

    /// <summary>会话内轮次序号，由 Handler 取当前最大值 + 1 分配。</summary>
    public long Sequence { get; private set; }

    public ConversationMessageStatus Status { get; private set; }

    /// <summary>失败原因（用户可读文案），仅 Failed 时有值。</summary>
    public string? ErrorMessage { get; private set; }

    public long ModelProviderId { get; private set; }

    public string ModelName { get; private set; } = null!;

    /// <summary>思考强度；空 = 跟随 Agent 默认。</summary>
    public ReasoningEffort? ReasoningEffort { get; private set; }

    public List<ConversationMessageEvent> Events { get; private set; } = [];

    private ConversationMessage()
    {
    }

    public static ConversationMessage Create(long conversationId, long sequence, long modelProviderId, string modelName, ReasoningEffort? reasoningEffort)
    {
        return new ConversationMessage
        {
            ConversationId = conversationId,
            Sequence = sequence,
            Status = ConversationMessageStatus.InProgress,
            ModelProviderId = modelProviderId,
            ModelName = modelName,
            ReasoningEffort = reasoningEffort,
        };
    }

    /// <summary>按产生顺序追加一条消息；工具结果必须能找到配对的工具调用，这是聚合内不变量。</summary>
    public void AppendEvent(ConversationMessageEvent @event)
    {
        foreach (var result in @event.Contents.OfType<FunctionResultContent>())
        {
            if (!Events.SelectMany(x => x.Contents).OfType<FunctionCallContent>().Any(x => x.CallId == result.CallId))
            {
                throw new UserFriendlyException($"工具结果「{result.CallId}」没有配对的工具调用。");
            }
        }

        @event.Attach(Id, Events.Count + 1);
        Events.Add(@event);
    }

    public void Complete() => Transition(ConversationMessageStatus.Completed);

    public void Fail(string message) => Transition(ConversationMessageStatus.Failed, message);

    public void Cancel() => Transition(ConversationMessageStatus.Cancelled);

    /// <summary>重新生成：移除用户消息之后的事件，状态回到进行中；用户消息本身保留。进行中的轮次不能重新生成。</summary>
    public void ResetForRegenerate()
    {
        if (Status == ConversationMessageStatus.InProgress)
        {
            throw new UserFriendlyException("轮次仍在生成中，不能重新生成。");
        }

        foreach (var @event in Events.Skip(1).ToList())
        {
            Events.Remove(@event);
        }

        Status = ConversationMessageStatus.InProgress;
        ErrorMessage = null;
    }

    private void Transition(ConversationMessageStatus status, string? errorMessage = null)
    {
        if (Status != ConversationMessageStatus.InProgress)
        {
            throw new UserFriendlyException($"轮次当前状态为「{Status}」，不能再变更为「{status}」。");
        }

        Status = status;
        ErrorMessage = errorMessage;
    }
}
