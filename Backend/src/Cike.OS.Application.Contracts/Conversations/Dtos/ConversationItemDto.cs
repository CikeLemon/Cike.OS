namespace Cike.OS.Application.Contracts.Conversations.Dtos;

public class ConversationItemDto : AuditedEntityDto<long>
{
    public string Title { get; set; } = string.Empty;

    /// <summary>会话里有消息正在等待用户确认工具调用。</summary>
    public bool HasPendingApproval { get; set; }
}