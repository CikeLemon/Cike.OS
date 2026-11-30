namespace Cike.OS.Application.Contracts.Conversations.Dtos;

/// <summary>创建会话并发出首条消息：Agent 创建时定、之后不可换；标题由首条消息生成。</summary>
public class CreateConversationDto : SendConversationMessageDto
{
    public long AgentId { get; set; }
}