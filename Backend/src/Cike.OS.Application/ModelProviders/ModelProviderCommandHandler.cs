using Cike.OS.Application.ModelProviders.Commands;
using Cike.OS.Application.ModelProviders.Queries;

namespace Cike.OS.Application.ModelProviders;

public class ModelProviderCommandHandler(IRepository<ModelProvider, long> modelProviders, IModelProviderModelPuller modelPuller)
{
    [LocalEventHandler]
    public async Task CreateAsync(CreateModelProviderCommand command, CancellationToken ct = default)
    {
        var dto = command.Dto;
        await ValidateAsync(dto.Name, null, ct);

        var provider = ModelProvider.Create(dto.Name, dto.Protocol, dto.BaseUrl, dto.ApiKey, dto.Setting,
            dto.Models.Select(x => ModelEntity.Create(x.Name, x.Description)));
        await modelProviders.InsertAsync(provider, cancellationToken: ct);
        command.Id = provider.Id;
    }

    [LocalEventHandler]
    public async Task UpdateAsync(UpdateModelProviderCommand command, CancellationToken ct = default)
    {
        var dto = command.Dto;
        await ValidateAsync(dto.Name, command.Id, ct);

        var provider = await FindWithModelsAsync(command.Id, ct);
        provider.Update(dto.Name, dto.Protocol, dto.BaseUrl, dto.ApiKey, dto.Setting,
            dto.Models.Select(x => ModelEntity.Create(x.Name, x.Description)));
        await modelProviders.UpdateAsync(provider, cancellationToken: ct);
    }

    [LocalEventHandler]
    public async Task DeleteAsync(DeleteModelProviderCommand command, CancellationToken ct = default)
    {
        var provider = await FindWithModelsAsync(command.Id, ct);
        await modelProviders.DeleteAsync(provider, cancellationToken: ct);
    }

    [LocalEventHandler]
    public async Task PullModelsAsync(PullModelsCommand command, CancellationToken ct = default)
    {
        command.Result = await modelPuller.PullAsync(command.Dto, ct);
    }

    private async Task ValidateAsync(string name, long? excludeId, CancellationToken ct)
    {
        if (await modelProviders.AnyAsync(x => x.Id != excludeId && x.Name == name, ct))
        {
            throw new UserFriendlyException($"模型提供方「{name}」已存在。");
        }
    }

    private async Task<ModelProvider> FindWithModelsAsync(long id, CancellationToken ct)
    {
        var provider = (await modelProviders.ToListAsync(modelProviders.WithDetails(x => x.Models).Where(x => x.Id == id), ct)).FirstOrDefault();
        return provider ?? throw new UserFriendlyException("模型提供方不存在。");
    }
}
