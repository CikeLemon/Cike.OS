using Microsoft.Extensions.AI;

namespace Cike.OS.Application.Contracts.Conversations.Dtos;

/// <summary>消息事件：处理过程中产生的一条完整消息。</summary>
public class ConversationMessageEventItemDto
{
    public int Sequence { get; set; }

    public string Role { get; set; } = string.Empty;

    public IList<AIContent> Contents { get; set; } = [];
}