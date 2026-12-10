namespace Cike.OS.Domain.Entities;

/// <summary>
/// 会话文件：用户随一条消息发来的原始文件，不限格式。文件在消息发送时才保存，
/// 所以它一定属于某个会话，并记录属于哪条助手消息（即处理这次发送的那条消息）。
/// </summary>
public class ConversationFile : FullAuditedAggregateRoot<long>, IMultiTenant
{
    public long TenantId { get; set; }

    public long ConversationId { get; private set; }

    public long ConversationMessageId { get; private set; }

    public string Name { get; private set; } = null!;

    public long Size { get; private set; }

    public string MimeType { get; private set; } = null!;

    /// <summary>相对存储根目录的路径。</summary>
    public string StoragePath { get; private set; } = null!;

    private ConversationFile()
    {
    }

    public static ConversationFile Create(long conversationId, long messageId, string name, long size, string mimeType, string storagePath)
    {
        return new ConversationFile
        {
            ConversationId = conversationId,
            ConversationMessageId = messageId,
            Name = name,
            Size = size,
            MimeType = mimeType,
            StoragePath = storagePath,
        };
    }

    public static ConversationFile Create(string name, long size, string mimeType, string storagePath)
    {
        return new ConversationFile
        {
            Name = name,
            Size = size,
            MimeType = mimeType,
            StoragePath = storagePath,
        };
    }

    public void UpdateConversationId(long conversationId)
    {
        ConversationId = conversationId;
    }

    public void UpdateConversationMessageId(long messageId)
    {
        ConversationMessageId = messageId;
    }
}
