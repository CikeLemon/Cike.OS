using Cike.OS.Domain.Shared.Enums;

namespace Cike.OS.Application.Contracts.Memories.Dtos;

public class UpdateMemoryEntryDto
{
    public MemoryType Type { get; set; }

    public string Content { get; set; } = string.Empty;

    public bool IsPinned { get; set; }
}