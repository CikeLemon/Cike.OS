using Cike.Cqrs.Queries;
using Cike.OS.Application.Contracts.Memories.Dtos;

namespace Cike.OS.Application.Memories.Queries;

public record GetMemoryEntryDetailQuery(long Id) : Query<MemoryEntryDetailDto>;
