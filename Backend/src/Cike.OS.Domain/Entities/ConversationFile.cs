namespace Cike.OS.Domain.Entities;

public class ConversationFile : FullAuditedAggregateRoot<long>, IMultiTenant
{
    public long TenantId { get; set; }

    public long ConversationId { get; private set; }

    public string Name { get; private set; } = null!;

    public long Size { get; private set; }

    public string MimeType { get; private set; } = null!;

    public string StoragePath { get; private set; } = null!;

    private ConversationFile()
    {
    }
}
