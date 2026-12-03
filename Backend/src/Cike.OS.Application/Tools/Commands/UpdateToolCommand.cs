namespace Cike.OS.Application.Tools.Commands;

public record UpdateToolCommand(long Id, UpdateToolDto Dto) : Command;
