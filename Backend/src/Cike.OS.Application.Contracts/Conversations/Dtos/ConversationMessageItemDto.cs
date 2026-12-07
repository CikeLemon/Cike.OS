using Cike.OS.Domain.Shared.Enums;

namespace Cike.OS.Application.Contracts.Conversations.Dtos;

/// <summary>会话详情里的一条助手消息（一次处理过程）及其事件。</summary>
public class ConversationMessageItemDto
{
    public long Id { get; set; }

    public long Sequence { get; set; }

    public ConversationMessageStatus Status { get; set; }

    public string? ErrorMessage { get; set; }

    public long? SupersededByMessageId { get; set; }

    public List<ConversationMessageEventItemDto> Events { get; set; } = [];
}