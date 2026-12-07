namespace Cike.OS.Application.Conversations;

/// <summary>一条助手消息处理结束：据此在后台抽取记忆。</summary>
public record MessageCompletedEvent(long TenantId, string UserId, long ConversationId, long MessageId, long ModelProviderId, string ModelName) : BackgroundEvent;