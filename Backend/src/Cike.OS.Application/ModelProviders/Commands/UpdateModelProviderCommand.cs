namespace Cike.OS.Application.ModelProviders.Commands;

public record UpdateModelProviderCommand(long Id, UpdateModelProviderDto Dto) : Command;
