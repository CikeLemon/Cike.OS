namespace Cike.OS.Memory;

/// <summary>情景记忆的一次命中：Id 与原文。</summary>
public sealed record EpisodicHit(string Id, float Score, string Text);
