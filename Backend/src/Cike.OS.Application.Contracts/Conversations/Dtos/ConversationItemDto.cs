using Cike.Contracts.EntityDtos;

namespace Cike.OS.Application.Contracts.Conversations.Dtos;

/// <summary>会话列表的一行：标题与所属 Agent（Agent 已删除时名称为「Agent 已删除」）。</summary>
public class ConversationItemDto : AuditedEntityDto<long>
{
    public string Title { get; set; } = string.Empty;

    public long AgentId { get; set; }

    public string AgentName { get; set; } = string.Empty;
}
