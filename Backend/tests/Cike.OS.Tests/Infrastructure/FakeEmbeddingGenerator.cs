using Microsoft.Extensions.AI;

namespace Cike.OS.Tests.Infrastructure;

/// <summary>
/// 确定性假 embedding：同样文本得到同样向量，不同文本向量不同（按字符把权重撒到各维上）。
/// 不碰真实模型，给内存向量库与索引同步的用例用。
/// </summary>
public sealed class FakeEmbeddingGenerator : IEmbeddingGenerator<string, Embedding<float>>
{
    public const int DefaultDimension = 16;

    private readonly int _dimension;

    public FakeEmbeddingGenerator(int dimension = DefaultDimension)
    {
        _dimension = dimension;
    }

    public object? GetService(Type serviceType, object? key = null) =>
        serviceType == typeof(IEmbeddingGenerator<string, Embedding<float>>) ? this : null;

    public void Dispose()
    {
    }

    public Task<GeneratedEmbeddings<Embedding<float>>> GenerateAsync(
        IEnumerable<string> values,
        EmbeddingGenerationOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var embeddings = new GeneratedEmbeddings<Embedding<float>>();
        foreach (var text in values)
        {
            embeddings.Add(new Embedding<float>(VectorFor(text)));
        }

        return Task.FromResult(embeddings);
    }

    private float[] VectorFor(string text)
    {
        var vector = new float[_dimension];
        foreach (var character in text)
        {
            vector[(character * 31 + text.Length) % _dimension] += 1f;
        }

        return vector;
    }
}
