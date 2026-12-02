namespace Cike.OS.Vector.Milvus;

/// <summary>Milvus 连接配置：Endpoint 为空表示没配 Milvus，由模块落到进程内实现。</summary>
public sealed class MilvusVectorOptions
{
    public const string SectionName = "Milvus";

    /// <summary>Milvus 地址，如 http://localhost:19530。</summary>
    public string Endpoint { get; set; } = string.Empty;

    public string Database { get; set; } = "default";
}
