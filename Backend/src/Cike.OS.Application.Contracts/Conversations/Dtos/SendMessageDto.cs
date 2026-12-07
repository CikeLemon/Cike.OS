using Microsoft.Extensions.AI;

namespace Cike.OS.Application.Contracts.Conversations.Dtos;

/// <summary>发送一条消息：内容数组（文字 / 文件）加上这次使用的模型。文件以 DataContent 形式随请求提交。</summary>
public class SendMessageDto
{
    public IList<AIContent> Contents { get; set; } = [];

    public long ModelProviderId { get; set; }

    public string ModelName { get; set; } = string.Empty;

    /// <summary>重新生成时带上被取代的那条助手消息。</summary>
    public long? RegenerateMessageId { get; set; }
}