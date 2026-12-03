namespace Cike.OS.Application.ModelProviders;

public interface IModelProviderModelPuller
{
    Task<List<string>> PullAsync(IModelProviderConnection connection, CancellationToken ct = default);
}
