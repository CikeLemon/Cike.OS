using Cike.OS.Application.Contracts.Memories.Dtos;
using Cike.OS.Domain.Shared.Enums;

namespace Cike.OS.Application.Memories.Queries;

public record GetMemoryEntryPagedListQuery(MemoryType? Type, string? Keyword, PagedAndSortedResultRequest Paging) : Query<PagedResultDto<MemoryEntryItemDto>>;