using Cike.Cqrs.Commands;
using Cike.OS.Application.Contracts.Memories.Dtos;

namespace Cike.OS.Application.Memories.Commands;

public record UpdateMemoryEntryCommand(long Id, UpdateMemoryEntryDto Dto) : Command;
