using Cike.Data.Domain.Repositories;

namespace Cike.OS.Runtime;

/// <summary>
/// 历史检索：用本轮用户文本做向量检索，范围限本会话已被摘要覆盖的轮次（sequence ≤ SummaryUpToSequence），
/// 命中后回 MySQL 取原文。embedding / 向量库任何异常都降级为空并记日志，不阻塞对话。
/// </summary>
public sealed class ConversationArchivalSearch(
    IEmbeddingGeneratorFactory embeddingFactory,
    IVectorStore vectorStore,
    IReadOnlyRepository<ConversationMessageEvent, long> eventRepository,
    IOptions<ConversationRuntimeOptions> options,
    ILogger<ConversationArchivalSearch> logger) : ITransientDependency
{
    public async Task<IReadOnlyList<string>> SearchAsync(TurnRequest request, CancellationToken cancellationToken = default)
    {
        var query = ConversationSummarizer.TextOf(request.UserMessage);
        var generator = embeddingFactory.Create();
        if (generator == null || string.IsNullOrWhiteSpace(query) || request.SummaryUpToSequence == null)
        {
            return [];
        }

        try
        {
            var generated = await generator.GenerateAsync(new List<string> { query }, cancellationToken: cancellationToken);
            Embedding<float> first = generated[0];
            ReadOnlyMemory<float> embedding = first.Vector;
            var filter = new VectorFilter(
                new Dictionary<string, long>
                {
                    ["tenant_id"] = request.TenantId,
                    ["conversation_id"] = request.ConversationId,
                },
                "sequence",
                request.SummaryUpToSequence);
            var hits = await vectorStore.SearchAsync(options.Value.VectorCollection, embedding, options.Value.ArchivalTopK, filter, cancellationToken);
            if (hits.Count == 0)
            {
                return [];
            }

            var ids = hits.Select(x => x.Id).ToList();
            using var _ = eventRepository.BeginAsNoTracking();
            var events = await eventRepository.GetListAsync(x => ids.Contains(x.Id), cancellationToken: cancellationToken);
            var texts = events.ToDictionary(
                x => x.Id,
                x => string.Join("\n", x.Contents.OfType<TextContent>().Select(c => c.Text).Where(t => !string.IsNullOrWhiteSpace(t))));

            return hits
                .OrderByDescending(x => x.Score)
                .Where(x => texts.TryGetValue(x.Id, out var text) && !string.IsNullOrWhiteSpace(text))
                .Select(x => texts[x.Id])
                .ToList();
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogWarning(exception, "Archival retrieval failed and is skipped for conversation turn.");
            return [];
        }
    }
}
