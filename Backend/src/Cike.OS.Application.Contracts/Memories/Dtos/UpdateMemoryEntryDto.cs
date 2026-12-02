using Cike.OS.Domain.Shared.Enums;

namespace Cike.OS.Application.Contracts.Memories.Dtos;

/// <summary>编辑记忆条目：所属 Agent 与用户不可变，不进这里。</summary>
public class UpdateMemoryEntryDto
{
    public MemoryType Type { get; set; }

    public string Content { get; set; } = null!;
}
