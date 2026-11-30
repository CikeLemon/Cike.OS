using Cike.Cqrs.Commands;

namespace Cike.OS.Application.Conversations.Commands;

/// <summary>删除会话：连带删轮次与消息、向量、文件行与磁盘文件。</summary>
public record DeleteConversationCommand(long Id) : Command;