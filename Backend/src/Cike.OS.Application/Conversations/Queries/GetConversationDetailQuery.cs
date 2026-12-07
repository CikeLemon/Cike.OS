using Cike.OS.Application.Contracts.Conversations.Dtos;

namespace Cike.OS.Application.Conversations.Queries;

public record GetConversationDetailQuery(long Id) : Query<ConversationDetailDto>;