namespace Cike.OS.Domain.Entities;

/// <summary>
/// 助手消息：一次处理过程（调用模型、调用工具、等待用户确认），见 docs/adr/0003。
/// 过程中每次模型调用产生的完整消息作为 <see cref="Events"/> 追加保存，只追加、不改写、不删除。
/// </summary>
public class ConversationMessage : FullAuditedAggregateRoot<long>, IMultiTenant
{
    /// <summary>CompletedAt 的初始值：这条消息还没有结束（1970-01-01）。</summary>
    public static readonly DateTime NotCompleted = new(1970, 1, 1);

    public long TenantId { get; set; }

    public long ConversationId { get; private set; }

    /// <summary>在会话内的序号，从 1 起递增。由数据库在插入时分配（见 docs/adr/0004），程序只读。</summary>
    public long Sequence { get; private set; }

    public ConversationMessageStatus Status { get; private set; }

    public string? ErrorMessage { get; private set; }

    public long ModelProviderId { get; private set; }

    public string ModelName { get; private set; } = null!;

    /// <summary>被哪条消息取代（重新生成后旧消息不再显示）；为空表示仍是有效的回复。</summary>
    public long? SupersededByMessageId { get; private set; }

    /// <summary>处理结束（完成、失败或取消）的时间；还没有结束时是 <see cref="NotCompleted"/>。等待确认不算结束。</summary>
    public DateTime CompletedAt { get; private set; } = NotCompleted;

    public List<ConversationMessageEvent> Events { get; private set; } = [];

    private ConversationMessage()
    {
    }

    public static ConversationMessage Create(long conversationId, long modelProviderId, string modelName)
    {
        return new ConversationMessage
        {
            ConversationId = conversationId,
            Status = ConversationMessageStatus.InProgress,
            ModelProviderId = modelProviderId,
            ModelName = modelName,
        };
    }

    /// <summary>模型要调用需要确认的工具，停下来等用户决定。</summary>
    public void WaitForApproval()
    {
        Status = ConversationMessageStatus.WaitingApproval;
    }

    /// <summary>用户已做出决定，继续处理。</summary>
    public void Resume()
    {
        Status = ConversationMessageStatus.InProgress;
    }

    public void Complete()
    {
        Status = ConversationMessageStatus.Completed;
        CompletedAt = DateTime.Now;
    }

    public void Fail(string message)
    {
        Status = ConversationMessageStatus.Failed;
        ErrorMessage = message;
        CompletedAt = DateTime.Now;
    }

    public void Cancel()
    {
        Status = ConversationMessageStatus.Cancelled;
        CompletedAt = DateTime.Now;
    }

    public void Supersede(long newMessageId)
    {
        SupersededByMessageId = newMessageId;
    }
}
