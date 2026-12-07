namespace Cike.OS.Application.ConversationMessages.Commands;

/// <summary>停止一条正在处理的助手消息。</summary>
public record CancelMessageCommand(long Id) : Command;