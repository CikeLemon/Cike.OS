using Cike.Contracts.EntityDtos;

namespace Cike.OS.Application.Contracts.Conversations.Dtos;

/// <summary>一个轮次（历史接口的一行）：状态、错误、模型与思考强度快照，以及它的全部消息。</summary>
public class ConversationMessageItemDto : AuditedEntityDto<long>
{
    public long Sequence { get; set; }

    public ConversationMessageStatus Status { get; set; }

    public string? ErrorMessage { get; set; }

    public string ModelName { get; set; } = null!;

    public ReasoningEffort? ReasoningEffort { get; set; }

    public List<ConversationMessageEventItemDto> Events { get; set; } = [];
}