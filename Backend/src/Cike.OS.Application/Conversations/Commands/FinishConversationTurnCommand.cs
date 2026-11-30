using Cike.Cqrs.Commands;
using Cike.OS.Runtime;

namespace Cike.OS.Application.Conversations.Commands;

/// <summary>事件流走完后落库：追加响应消息、设置轮次状态、推进会话摘要。由端点在流结束后发布（独立于首轮的事务）。</summary>
public record FinishConversationTurnCommand(
    long TurnId,
    ConversationMessageStatus Status,
    string? ErrorMessage,
    IList<ChatMessage> Responses,
    IReadOnlyDictionary<string, int> ToolDurations,
    SummaryUpdate? Summary) : Command;