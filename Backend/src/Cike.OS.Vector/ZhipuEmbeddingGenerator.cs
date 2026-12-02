using System.ClientModel;
using Cike.Core.DependencyInjection;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Options;
using OpenAI;

namespace Cike.OS.Vector;

/// <summary>
/// 智谱 embedding：沿用 M.E.AI 的 <see cref="IEmbeddingGenerator{TInput,TEmbedding}"/>，换计算方式等于换 DI 注册的实现。
/// 接口与 OpenAI /v1/embeddings 同形，用 OpenAI 客户端把根地址指到智谱即可；单次请求最多 MaxBatchSize 条，超出分批。
/// 标记接口自动注册，不在任何宿主模块里手写注册。
/// </summary>
public sealed class ZhipuEmbeddingGenerator(IOptions<ZhipuEmbeddingOptions> options)
    : IEmbeddingGenerator<string, Embedding<float>>, ISingletonDependency
{
    private readonly Lazy<IEmbeddingGenerator<string, Embedding<float>>> _inner = new(() =>
    {
        var client = new OpenAIClient(
            new ApiKeyCredential(options.Value.ApiKey),
            new OpenAIClientOptions { Endpoint = new Uri(options.Value.BaseAddress) });
        return client.GetEmbeddingClient(options.Value.Model).AsIEmbeddingGenerator(options.Value.Dimensions);
    });

    public object? GetService(Type serviceType, object? key = null) =>
        serviceType == typeof(IEmbeddingGenerator<string, Embedding<float>>) ? this : null;

    public void Dispose()
    {
        if (_inner.IsValueCreated)
        {
            _inner.Value.Dispose();
        }
    }

    public async Task<GeneratedEmbeddings<Embedding<float>>> GenerateAsync(
        IEnumerable<string> values,
        EmbeddingGenerationOptions? generationOptions = null,
        CancellationToken cancellationToken = default)
    {
        // 智谱单次数组有上限：超出分批发，再按原顺序拼回去
        var batches = await Task.WhenAll(values.Chunk(options.Value.MaxBatchSize)
            .Select(batch => _inner.Value.GenerateAsync(batch, generationOptions, cancellationToken)));
        return new GeneratedEmbeddings<Embedding<float>>(batches.SelectMany(batch => batch));
    }
}
