namespace Cike.OS.Domain.Entities;

/// <summary>
/// 会话文件（独立聚合根）：用户上传的图片或文档，先上传、后随消息发送；上传时会话可能还不存在，
/// <see cref="ConversationId"/> 在发送时回填。文件归上传者所有，只有上传者能在消息里引用。
/// </summary>
public class ConversationFile : FullAuditedAggregateRoot<long>, IMultiTenant
{
    public long TenantId { get; set; }

    public long? ConversationId { get; private set; }

    /// <summary>上传者的用户 Id。</summary>
    public string UploaderId { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public long Size { get; private set; }

    public string MimeType { get; private set; } = null!;

    /// <summary>相对存储根的路径；物理位置由存储抽象负责解析。</summary>
    public string StoragePath { get; private set; } = null!;

    private ConversationFile()
    {
    }

    public static ConversationFile Create(string uploaderId, string name, string mimeType, long size)
    {
        return new ConversationFile
        {
            UploaderId = uploaderId,
            Name = name,
            MimeType = mimeType,
            Size = size,
            // 路径以 Id 命名，Id 在插入时生成：先落空串占位，落盘后回填
            StoragePath = string.Empty,
        };
    }

    public void AttachTo(long conversationId)
    {
        ConversationId = conversationId;
    }

    /// <summary>落盘后回填路径（Id 在插入时生成，路径以 Id 命名）。</summary>
    public void SetStoragePath(string storagePath)
    {
        StoragePath = storagePath;
    }
}
