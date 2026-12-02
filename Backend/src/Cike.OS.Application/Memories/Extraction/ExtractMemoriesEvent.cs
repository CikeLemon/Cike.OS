using Cike.EventBus.Local;

namespace Cike.OS.Application.Memories.Extraction;

/// <summary>
/// 后台事件：对某个会话里一段轮次（序号区间，含两端）做一次记忆提取。
/// 由会话运行时的应用层用例在轮次结束后发布，发布方负责游标推进、不重复发同一区间。
/// 携带租户 / 用户 / 模型：后台 Scope 不继承请求上下文，消费时按这里的值恢复。
/// </summary>
public record ExtractMemoriesEvent(
    long TenantId,
    long? UserId,
    long AgentId,
    long ConversationId,
    long FromSequence,
    long ToSequence,
    long ModelProviderId,
    string ModelName) : BackgroundEvent;
