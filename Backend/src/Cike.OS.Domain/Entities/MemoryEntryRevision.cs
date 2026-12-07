namespace Cike.OS.Domain.Entities;

/// <summary>记忆条目的一次修订：做了什么、修订前后的内容、来自哪个会话。</summary>
public class MemoryEntryRevision : FullAuditedEntity<long>, IMultiTenant
{
    public long TenantId { get; set; }

    public long MemoryEntryId { get; private set; }

    public MemoryRevisionAction Action { get; private set; }

    public string? OldContent { get; private set; }

    public string? NewContent { get; private set; }

    public long SourceConversationId { get; private set; }

    private MemoryEntryRevision()
    {
    }

    public static MemoryEntryRevision Create(MemoryRevisionAction action, string? oldContent, string? newContent, long sourceConversationId)
    {
        return new MemoryEntryRevision
        {
            Action = action,
            OldContent = oldContent,
            NewContent = newContent,
            SourceConversationId = sourceConversationId,
        };
    }
}
