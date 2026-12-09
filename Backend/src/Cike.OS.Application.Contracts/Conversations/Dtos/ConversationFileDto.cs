namespace Cike.OS.Application.Contracts.Conversations.Dtos;

public class ConversationFileDto : AuditedEntityDto<long>
{
    public long ConversationId { get; set; }

    public long ConversationMessageId { get; set; }

    public string Name { get; set; } = null!;

    public long Size { get; set; }

    public string MimeType { get; set; } = null!;

    /// <summary>相对存储根目录的路径。</summary>
    public string StoragePath { get; set; } = null!;
}
