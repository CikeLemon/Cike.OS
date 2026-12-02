using Cike.Cqrs.Queries;
using Cike.Contracts.EntityDtos;
using Cike.OS.Application.Contracts.Memories.Dtos;

namespace Cike.OS.Application.Memories.Queries;

public record GetMemoryEntryPagedListQuery(GetMemoryEntryPagedListRequestDto Dto) : Query<PagedResultDto<MemoryEntryItemDto>>;
