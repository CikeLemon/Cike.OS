namespace Cike.OS.Application.Contracts.Conversations.Dtos;

/// <summary>
/// 发送一条消息：文本与文件至少一项；模型随请求指定（运行时选），思考强度可空（跟随 Agent 默认）。
/// 文件是先上传拿到的 Id。
/// </summary>
public class SendConversationMessageDto
{
    public string? Text { get; set; }

    public List<long>? FileIds { get; set; }

    public long ModelProviderId { get; set; }

    public string ModelName { get; set; } = null!;

    public ReasoningEffort? ReasoningEffort { get; set; }
}