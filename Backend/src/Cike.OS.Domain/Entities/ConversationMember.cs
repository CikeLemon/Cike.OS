namespace Cike.OS.Domain.Entities;

/// <summary>会话的一个成员。</summary>
public class ConversationMember : FullAuditedEntity<long>, IMultiTenant
{
    public long TenantId { get; set; }

    public long ConversationId { get; private set; }

    public string MemberId { get; private set; } = null!;

    public ConversationMemberRole Role { get; private set; }

    private ConversationMember()
    {
    }

    public static ConversationMember Create(string memberId, ConversationMemberRole role)
    {
        return new ConversationMember
        {
            MemberId = memberId,
            Role = role,
        };
    }
}
