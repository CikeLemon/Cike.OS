using Cike.Cqrs.Commands;
using Cike.OS.Application.Contracts.Memories.Dtos;

namespace Cike.OS.Application.Memories.Commands;

public record CreateMemoryEntryCommand(CreateMemoryEntryDto Dto) : Command
{
    public long Id { get; set; }
}
