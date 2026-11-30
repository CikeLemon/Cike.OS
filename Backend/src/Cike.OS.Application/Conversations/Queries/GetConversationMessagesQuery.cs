using Cike.Cqrs.Queries;
using Cike.OS.Application.Contracts.Conversations.Dtos;

namespace Cike.OS.Application.Conversations.Queries;

/// <summary>向上翻页：取序号小于 Before 的前 PageSize 轮，按序号升序返回；会话不存在时 Result 为空。</summary>
public record GetConversationMessagesQuery(long ConversationId, long? Before, int PageSize) : Query<List<ConversationMessageItemDto>?>;