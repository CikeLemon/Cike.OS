using Cike.Cqrs.Queries;
using Cike.Contracts.EntityDtos;
using Cike.OS.Application.Contracts.Conversations.Dtos;

namespace Cike.OS.Application.Conversations.Queries;

public record GetConversationPagedListQuery(PagedAndSortedResultRequest Paging) : Query<PagedResultDto<ConversationItemDto>?>;