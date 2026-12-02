namespace Cike.OS.Vector;

/// <summary>一次检索的命中：Id 用于回关系库取原文，Score 是余弦相似度。</summary>
public sealed record VectorSearchHit(string Id, float Score, Dictionary<string, string> Metadata);
