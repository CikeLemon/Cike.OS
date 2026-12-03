namespace Cike.OS.Domain.Entities;

public class Conversation : FullAuditedAggregateRoot<long>, IMultiTenant
{
    public long TenantId { get; set; }

    public string Title { get; private set; } = null!;

    public string? Summary { get; private set; }

    public long? SummaryUpToSequence { get; private set; }

    private Conversation()
    {
    }
}
