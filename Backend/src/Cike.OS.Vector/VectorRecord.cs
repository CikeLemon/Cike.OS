namespace Cike.OS.Vector;

/// <summary>一条向量记录：Id 是关系库里的主键字符串，Metadata 是检索过滤用的标量字段，其中 <c>text</c> 是原文。</summary>
public sealed record VectorRecord(string Id, ReadOnlyMemory<float> Vector, Dictionary<string, string> Metadata);
