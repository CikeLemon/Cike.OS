namespace Cike.OS.Runtime;

/// <summary>会话运行时的全部阈值（spec 0014），绑定配置节 Conversation。</summary>
public sealed class ConversationRuntimeOptions
{
    public const string SectionName = "Conversation";

    /// <summary>会话摘要触发阈值：窗口原文 + 旧摘要的估算 token 超过它就压缩最旧的一半轮次。</summary>
    public int SummaryThresholdTokens { get; set; } = 12_000;

    /// <summary>提供历史的窗口轮数。</summary>
    public int WindowMessages { get; set; } = 20;

    /// <summary>历史检索取前几条命中。</summary>
    public int ArchivalTopK { get; set; } = 5;

    /// <summary>轮内压缩触发阈值（MAF CompactionProvider）。</summary>
    public int CompactionThresholdTokens { get; set; } = 100_000;

    /// <summary>文档提取正文的最大字符数，超出截断。</summary>
    public int MaxExtractedTextChars { get; set; } = 100_000;

    /// <summary>MCP 连接池：条目上限与空闲超时（StdIO 连接用更短的超时）。</summary>
    public int McpCacheMaxEntries { get; set; } = 64;

    public TimeSpan McpIdleTimeout { get; set; } = TimeSpan.FromMinutes(10);

    public TimeSpan McpStdioIdleTimeout { get; set; } = TimeSpan.FromMinutes(2);

    /// <summary>embedding 提供方 Id 与模型名；为 0 / 空表示不启用向量检索。</summary>
    public long EmbeddingProviderId { get; set; }

    public string EmbeddingModel { get; set; } = string.Empty;

    /// <summary>向量集合名。</summary>
    public string VectorCollection { get; set; } = "conversation_event_vectors";

    /// <summary>技能包根目录（与 SkillStorage:RootPath 同值），技能工具读取 SKILL.md 用。</summary>
    public string SkillStorageRoot { get; set; } = "data/skills";
}
