using Cike.OS.Application.ModelProviders.Queries;

namespace Cike.OS.Application.ModelProviders;

public class ModelProviderQueryHandler(
    IReadOnlyRepository<ModelProvider, long> modelProviders,
    IReadOnlyRepository<ModelEntity, long> models)
{
    [LocalEventHandler]
    public async Task GetPagedListAsync(GetModelProviderPagedListQuery query, CancellationToken ct = default)
    {
        using (modelProviders.BeginAsNoTracking())
        {
            var keyword = query.Keyword;
            var (total, providers) = await modelProviders.GetPagedListAsync(query.Paging,
                x => keyword == null || x.Name.Contains(keyword), ct);

            var items = providers.Adapt<List<ModelProviderItemDto>>();
            var providerIds = providers.Select(x => x.Id).ToList();
            var modelCounts = (await models.ToListAsync(
                    models.GetQueryable().Where(x => providerIds.Contains(x.ModelProviderId)).Select(x => x.ModelProviderId), ct))
                .GroupBy(x => x)
                .ToDictionary(g => g.Key, g => g.Count());

            for (var i = 0; i < items.Count; i++)
            {
                items[i].ModelCount = modelCounts.GetValueOrDefault(providers[i].Id);
            }

            query.Result = new PagedResultDto<ModelProviderItemDto>(total, items);
        }
    }

    [LocalEventHandler]
    public async Task GetDetailAsync(GetModelProviderDetailQuery query, CancellationToken ct = default)
    {
        using (modelProviders.BeginAsNoTracking())
        {
            var provider = (await modelProviders.ToListAsync(
                modelProviders.WithDetails(x => x.Models).Where(x => x.Id == query.Id), ct)).FirstOrDefault();

            query.Result = provider?.Adapt<ModelProviderDetailDto>();
        }
    }

    [LocalEventHandler]
    public async Task GetModelOptionListAsync(GetModelOptionListQuery query, CancellationToken ct = default)
    {
        using (modelProviders.BeginAsNoTracking())
        {
            var providers = await modelProviders.ToListAsync(modelProviders.WithDetails(x => x.Models), ct);
            query.Result = providers
                .Where(x => x.Models.Count > 0)
                .OrderBy(x => x.Id)
                .Select(x => new { x.Id, x.Name, x.Protocol, Models = x.Models.OrderBy(m => m.Id).ToList() })
                .ToList()
                .Adapt<List<ModelProviderOptionItemDto>>();
        }
    }
}
