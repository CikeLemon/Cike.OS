namespace Cike.OS.Memory;

/// <summary>记忆机制配置：集合名与各类上限，按模型窗口调。</summary>
public sealed class MemoryOptions
{
    public const string SectionName = "Memory";

    /// <summary>情景记忆（会话消息向量）的集合名。</summary>
    public string EpisodicCollectionName { get; set; } = "conversation_message_vectors";

    /// <summary>语义记忆（记忆条目向量索引）的集合名。</summary>
    public string SemanticCollectionName { get; set; } = "memory_entry_vectors";

    /// <summary>每轮按当前输入做情景检索最多注入的历史消息条数。</summary>
    public int RecallTopK { get; set; } = 5;

    /// <summary>每轮按当前输入做语义检索最多补充的条目数。</summary>
    public int SemanticRecallTopK { get; set; } = 5;

    /// <summary>常驻块（偏好 / 纠正类条目）的条数上限。</summary>
    public int ResidentMaxCount { get; set; } = 20;

    /// <summary>常驻块的字符上限。</summary>
    public int ResidentMaxChars { get; set; } = 4000;

    /// <summary>一条记忆的最大字符数（与 Content 列长一致）：模型吐出超过的内容直接跳过，不让一条超长拖垮整批提取。</summary>
    public int MaxContentLength { get; set; } = 2000;
}
