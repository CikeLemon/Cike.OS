namespace Cike.OS.Memory;

/// <summary>一条要写进情景记忆的消息：Id 由写入方生成（会话消息用事件 Id，运行时上下文提供者用随机 Id），原文随记录一起存。</summary>
public sealed record EpisodicMessage(string Id, string Text);
