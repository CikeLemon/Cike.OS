namespace Cike.OS.Memory;

/// <summary>语义记忆索引的一次命中：条目 Id、分数与原文。</summary>
public sealed record SemanticHit(long Id, float Score, string Text);
