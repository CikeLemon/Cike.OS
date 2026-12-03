namespace Cike.OS.Domain.Entities;

public class ConversationMessage : FullAuditedAggregateRoot<long>, IMultiTenant
{
    public long TenantId { get; set; }

    public long ConversationId { get; private set; }

    public long Sequence { get; private set; }

    public ConversationMessageStatus Status { get; private set; }

    public string? ErrorMessage { get; private set; }

    public long ModelProviderId { get; private set; }

    public string ModelName { get; private set; } = null!;

    public List<ConversationMessageEvent> Events { get; private set; } = [];

    private ConversationMessage()
    {
    }
}
