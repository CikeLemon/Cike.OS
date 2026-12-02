using Cike.OS.Domain.Shared.Enums;

namespace Cike.OS.Application.Contracts.Memories.Dtos;

/// <summary>管理端手动添加一条记忆：不选用户，对该 Agent 下全体用户生效。</summary>
public class CreateMemoryEntryDto
{
    public long AgentId { get; set; }

    public MemoryType Type { get; set; }

    public string Content { get; set; } = null!;
}
