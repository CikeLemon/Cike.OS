namespace Cike.OS.Application.Contracts.Conversations.Dtos;

public class ConversationDetailDto : AuditedEntityDto<long>
{
    public string Title { get; set; } = string.Empty;

    public List<ConversationMessageItemDto> Messages { get; set; } = [];
}