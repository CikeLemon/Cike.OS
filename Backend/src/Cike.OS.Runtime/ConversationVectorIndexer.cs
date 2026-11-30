using Cike.Data.Domain.Repositories;
using Microsoft.Extensions.Options;

namespace Cike.OS.Runtime;

/// <summary>
/// 按配置的提供方 Id + 模型名构造 embedding 生成器（跨租户读取提供方）；未配置返回 null，检索与写入都降级。
/// 测试用假实现替换本工厂。
/// </summary>
public sealed class ConfiguredEmbeddingGeneratorFactory(
    IOptions<ConversationRuntimeOptions> options,
    IServiceScopeFactory scopeFactory,
    ProtocolChatClientFactory chatClientFactory,
    ILogger<ConfiguredEmbeddingGeneratorFactory> logger) : IEmbeddingGeneratorFactory, ISingletonDependency
{
    private volatile IEmbeddingGenerator<string, Embedding<float>>? _generator;

    public IEmbeddingGenerator<string, Embedding<float>>? Create()
    {
        if (_generator != null)
        {
            return _generator;
        }

        var settings = options.Value;
        if (settings.EmbeddingProviderId == 0 || string.IsNullOrWhiteSpace(settings.EmbeddingModel))
        {
            return null;
        }

        try
        {
            using var scope = scopeFactory.CreateScope();
            var dataFilter = scope.ServiceProvider.GetRequiredService<IDataFilter>();
            using var _ = dataFilter.Disable<IMultiTenant>();
            var providerRepository = scope.ServiceProvider.GetRequiredService<IReadOnlyRepository<ModelProvider, long>>();
            var provider = providerRepository.GetQueryable().FirstOrDefault(x => x.Id == settings.EmbeddingProviderId);
            if (provider == null)
            {
                logger.LogWarning("Embedding provider {ProviderId} is not configured; archival retrieval is disabled.", settings.EmbeddingProviderId);
                return null;
            }

            _generator = chatClientFactory.CreateEmbeddingGenerator(provider, settings.EmbeddingModel);
            return _generator;
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Embedding generator is unavailable; archival retrieval is disabled.");
            return null;
        }
    }
}

public interface IVectorIndexer
{
    /// <summary>把一轮里用户 / 助手的文本消息向量化并写入向量库（幂等 upsert）。</summary>
    Task IndexTurnAsync(long turnId, CancellationToken cancellationToken = default);

    Task DeleteEventsAsync(IReadOnlyList<long> eventIds, CancellationToken cancellationToken = default);

    Task DeleteConversationAsync(long tenantId, long conversationId, CancellationToken cancellationToken = default);
}

/// <summary>轮次结束后的向量写入：在独立 Scope 里读事件，embedding / 向量库失败只记日志。</summary>
public sealed class ConversationVectorIndexer(
    IServiceScopeFactory scopeFactory,
    IEmbeddingGeneratorFactory embeddingFactory,
    IVectorStore vectorStore,
    IOptions<ConversationRuntimeOptions> options,
    ILogger<ConversationVectorIndexer> logger) : IVectorIndexer, ISingletonDependency
{
    public async Task IndexTurnAsync(long turnId, CancellationToken cancellationToken = default)
    {
        var generator = embeddingFactory.Create();
        if (generator == null)
        {
            return;
        }

        try
        {
            using var scope = scopeFactory.CreateScope();
            var turnRepository = scope.ServiceProvider.GetRequiredService<IReadOnlyRepository<ConversationMessage, long>>();
            using var _ = turnRepository.BeginAsNoTracking();
            var turns = await turnRepository.ToListAsync(
                turnRepository.WithDetails(x => x.Events).Where(x => x.Id == turnId),
                cancellationToken);
            var turn = turns.FirstOrDefault();
            if (turn == null)
            {
                return;
            }

            var texts = new List<(long Id, string Text)>();
            foreach (var @event in turn.Events)
            {
                var text = string.Join("\n", @event.Contents.OfType<TextContent>().Select(c => c.Text));
                if (!string.IsNullOrWhiteSpace(text) && !text.Contains("[附件：", StringComparison.Ordinal))
                {
                    texts.Add((@event.Id, text));
                }
            }
            
            if (texts.Count == 0)
            {
                return;
            }
            
            var vectors = await generator.GenerateAsync(texts.Select(x => x.Text).ToList(), cancellationToken: cancellationToken);
            var records = texts.Zip(vectors, (x, vector) => new VectorRecord(
                x.Id,
                vector.Vector,
                new Dictionary<string, long>
                {
                    ["tenant_id"] = turn.TenantId,
                    ["conversation_id"] = turn.ConversationId,
                    ["sequence"] = turn.Sequence,
                })).ToList();

            await vectorStore.EnsureCollectionAsync(options.Value.VectorCollection, records[0].Vector.Length, cancellationToken);
            await vectorStore.UpsertAsync(options.Value.VectorCollection, records, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning(exception, "Vector indexing failed for turn {TurnId}.", turnId);
        }
    }

    public Task DeleteEventsAsync(IReadOnlyList<long> eventIds, CancellationToken cancellationToken = default) =>
        eventIds.Count == 0
            ? Task.CompletedTask
            : vectorStore.DeleteAsync(options.Value.VectorCollection, eventIds, cancellationToken);

    public Task DeleteConversationAsync(long tenantId, long conversationId, CancellationToken cancellationToken = default) =>
        vectorStore.DeleteByFilterAsync(
            options.Value.VectorCollection,
            new VectorFilter(new Dictionary<string, long> { ["tenant_id"] = tenantId, ["conversation_id"] = conversationId }),
            cancellationToken);
}
