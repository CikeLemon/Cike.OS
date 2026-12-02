using Cike.Cqrs.Commands;

namespace Cike.OS.Application.Memories.Commands;

public record DeleteMemoryEntryCommand(long Id) : Command;
