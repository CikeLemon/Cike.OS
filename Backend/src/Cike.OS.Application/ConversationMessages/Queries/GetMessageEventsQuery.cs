using Cike.OS.Application.Contracts.Conversations.Dtos;

namespace Cike.OS.Application.ConversationMessages.Queries;

/// <summary>取一条助手消息已保存的全部事件；消息不存在或不属于当前用户时结果为空。</summary>
public record GetMessageEventsQuery(long Id) : Query<List<ConversationMessageEventItemDto>>
{
    /// <summary>这条消息当前的状态：实时推送用它判断处理是否还在进行。</summary>
    public ConversationMessageStatus Status { get; set; }
}