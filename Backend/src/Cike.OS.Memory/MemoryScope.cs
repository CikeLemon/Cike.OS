namespace Cike.OS.Memory;

/// <summary>
/// 记忆作用域：租户 → 用户 → Agent → 会话。写入时按会话打标，检索时把 ConversationId 置空即跨会话召回。
/// <see cref="UserId"/> 为空表示该 Agent 下全体用户共享的条目。
/// </summary>
public sealed record MemoryScope(long TenantId, long? UserId, long AgentId, long? ConversationId = null)
{
    public const string TenantField = "tenant_id";
    public const string UserField = "user_id";
    public const string AgentField = "agent_id";
    public const string ConversationField = "conversation_id";

    /// <summary>去掉会话维度的同一作用域：检索用。</summary>
    public MemoryScope AcrossConversations() => this with { ConversationId = null };

    /// <summary>向量记录的标量元数据：用户为空写 0。</summary>
    public Dictionary<string, string> ToMetadata()
    {
        var metadata = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [TenantField] = TenantId.ToString(System.Globalization.CultureInfo.InvariantCulture),
            [UserField] = (UserId ?? 0).ToString(System.Globalization.CultureInfo.InvariantCulture),
            [AgentField] = AgentId.ToString(System.Globalization.CultureInfo.InvariantCulture),
        };

        if (ConversationId is { } conversationId)
        {
            metadata[ConversationField] = conversationId.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        return metadata;
    }
}
