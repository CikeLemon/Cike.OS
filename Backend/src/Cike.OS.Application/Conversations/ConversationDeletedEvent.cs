namespace Cike.OS.Application.Conversations;

/// <summary>会话已删除：据此删掉磁盘上的会话文件。</summary>
public record ConversationDeletedEvent(IReadOnlyList<string> StoragePaths) : BackgroundEvent;