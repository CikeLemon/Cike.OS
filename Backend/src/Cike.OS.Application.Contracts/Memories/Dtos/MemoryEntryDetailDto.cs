using Cike.Contracts.EntityDtos;
using Cike.OS.Domain.Shared.Enums;

namespace Cike.OS.Application.Contracts.Memories.Dtos;

/// <summary>记忆条目详情：编辑表单回填的唯一来源，字段与列表行相同。</summary>
public class MemoryEntryDetailDto : AuditedEntityDto<long>
{
    public string Content { get; set; } = null!;

    public MemoryType Type { get; set; }

    public long AgentId { get; set; }

    public string AgentName { get; set; } = null!;

    /// <summary>所属用户；空 = 该 Agent 下全体用户共享。</summary>
    public long? UserId { get; set; }

    /// <summary>提取产生这条记忆的来源会话；手动添加为空。</summary>
    public long? SourceConversationId { get; set; }
}
