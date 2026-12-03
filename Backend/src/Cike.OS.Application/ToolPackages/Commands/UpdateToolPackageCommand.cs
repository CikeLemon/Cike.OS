namespace Cike.OS.Application.ToolPackages.Commands;

public record UpdateToolPackageCommand(long Id, UpdateToolPackageDto Dto) : Command;
