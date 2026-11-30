namespace Cike.OS.Application.Contracts.Conversations.Dtos;

/// <summary>上传结果：发送消息时带 FileId。</summary>
public class ConversationFileUploadResultDto
{
    public long FileId { get; set; }

    public string Name { get; set; } = string.Empty;

    public string MimeType { get; set; } = string.Empty;

    public long Size { get; set; }

    public string Url { get; set; } = string.Empty;
}