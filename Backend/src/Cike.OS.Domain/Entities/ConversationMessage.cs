namespace Cike.OS.Domain.Entities;

public class ConversationMessage : FullAuditedAggregateRoot<long>, IMultiTenant
{
    public static readonly DateTime NotCompleted = new(1970, 1, 1);

    public long TenantId { get; set; }

    public long ConversationId { get; private set; }

    public long Sequence { get; private set; }

    public ConversationMessageStatus Status { get; private set; }

    public string? ErrorMessage { get; private set; }

    public long ModelProviderId { get; private set; }

    public string ModelName { get; private set; } = null!;

    public long? SupersededByMessageId { get; private set; }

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

    public void WaitForApproval()
    {
        Status = ConversationMessageStatus.WaitingApproval;
    }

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
