using Cike.OS.Application.Contracts.Conversations.Dtos;

namespace Cike.OS.Application.Conversations.Queries;

public record GetConversationPagedListQuery(string? Keyword, PagedAndSortedResultRequest Paging) : Query<PagedResultDto<ConversationItemDto>>;