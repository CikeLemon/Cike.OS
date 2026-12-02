namespace Cike.OS.Vector;

/// <summary>智谱 embedding 配置：接口与 OpenAI /v1/embeddings 同形，维度随模型选项一并下发。</summary>
public sealed class ZhipuEmbeddingOptions
{
    public const string SectionName = "Zhipu";

    /// <summary>智谱开放平台 API Key；dev 环境也要配真实值，不做假实现回落。</summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>OpenAI 兼容的接口根地址（不含 /embeddings）。</summary>
    public string BaseAddress { get; set; } = "https://open.bigmodel.cn/api/paas/v4";

    /// <summary>向量模型名：embedding-3 或 embedding-2。</summary>
    public string Model { get; set; } = "embedding-3";

    /// <summary>向量维度：embedding-3 默认 2048，可选 256 / 512 / 1024 / 2048；embedding-2 固定 1024。向量集合的维度一律取这里。</summary>
    public int Dimensions { get; set; } = 2048;

    /// <summary>单次请求最多携带的文本条数（智谱 embedding-3 的数组上限）。</summary>
    public int MaxBatchSize { get; set; } = 64;
}
