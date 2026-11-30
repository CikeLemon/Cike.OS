namespace Cike.OS.Application.Contracts.Conversations.Dtos;

/// <summary>消息里引用的一个文件（由 DataContent 的 cikefile 引用回填）。</summary>
public class ConversationFileItemDto
{
    public long FileId { get; set; }

    public string Name { get; set; } = string.Empty;

    public string MimeType { get; set; } = string.Empty;

    public long Size { get; set; }
}