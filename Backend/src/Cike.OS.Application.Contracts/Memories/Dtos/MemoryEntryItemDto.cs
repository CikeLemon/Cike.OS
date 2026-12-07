using Cike.OS.Domain.Shared.Enums;

namespace Cike.OS.Application.Contracts.Memories.Dtos;

public class MemoryEntryItemDto : AuditedEntityDto<long>
{
    public MemoryType Type { get; set; }

    public string Content { get; set; } = string.Empty;

    public int Importance { get; set; }

    public MemoryEntryStatus Status { get; set; }

    public bool IsPinned { get; set; }

    public DateTime? LastUsedAt { get; set; }
}