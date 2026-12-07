using Microsoft.Extensions.AI;

namespace Cike.OS.Application.Contracts.Conversations.Dtos;

/// <summary>消息事件：处理过程中产生的一条完整消息。</summary>
public class ConversationMessageEventItemDto
{
    public int Sequence { get; set; }

    public string Role { get; set; } = string.Empty;

    public IList<AIContent> Contents { get; set; } = [];

    /// <summary>产生这条事件的耗时（毫秒）：模型回复是那次模型调用的耗时，工具结果是那次工具调用的耗时；用户输入没有。</summary>
    public int? Duration { get; set; }
}