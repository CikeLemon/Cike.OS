using Cike.Cqrs.Queries;

namespace Cike.OS.Application.Conversations.Queries;

/// <summary>读一个会话文件的元信息（只允许上传者本人）。</summary>
public record GetConversationFileQuery(long FileId) : Query<ConversationFileDownloadResult?>;

public sealed record ConversationFileDownloadResult(string Name, string MimeType, string StoragePath);