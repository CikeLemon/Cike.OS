using Cike.OS.Runtime;

namespace Cike.OS.Application.Conversations.Runtime;

/// <summary>在后台处理一条助手消息（带决定时表示接着一次等待确认继续）。</summary>
public record ProcessMessageEvent(long TenantId, long MessageId, ToolCallDecision? Decision = null) : BackgroundEvent;