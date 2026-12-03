namespace Cike.OS.Application.Tools.Commands;

public record CreateToolCommand(CreateToolDto Dto) : Command
{
    public long Id { get; set; }
}
