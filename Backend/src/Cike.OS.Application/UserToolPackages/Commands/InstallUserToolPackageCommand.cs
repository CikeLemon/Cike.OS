namespace Cike.OS.Application.UserToolPackages.Commands;

public record InstallUserToolPackageCommand(InstallUserToolPackageDto Dto) : Command
{
    public long Id { get; set; }
}
