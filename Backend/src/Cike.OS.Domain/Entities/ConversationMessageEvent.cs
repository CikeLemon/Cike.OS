using Microsoft.Extensions.AI;

namespace Cike.OS.Domain.Entities;

public class ConversationMessageEvent : FullAuditedEntity<long>, IMultiTenant
{
    public long TenantId { get; set; }

    public long ConversationMessageId { get; private set; }

    public int Sequence { get; private set; }

    public ChatRole Role { get; private set; }

    public IList<AIContent> Contents { get; private set; } = [];

    public int? Duration { get; private set; }

    private ConversationMessageEvent()
    {
    }
}
