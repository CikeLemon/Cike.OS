namespace Cike.OS.Application.ModelProviders.Commands;

public record PullModelsCommand(PullModelsDto Dto) : Command
{
    public List<string> Result { get; set; } = [];
}
