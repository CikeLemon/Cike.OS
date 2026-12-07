using Cike.OS.Application.Conversations.Queries;
using Microsoft.Extensions.AI;

namespace Cike.OS.Application.Conversations;

public class ConversationQueryHandler(
    IReadOnlyRepository<Conversation, long> conversations,
    IReadOnlyRepository<ConversationMessage, long> messages,
    IReadOnlyRepository<ConversationMessageEvent, long> events,
    ICurrentUser currentUser)
{
    private long UserId => currentUser.GetUserId();

    [LocalEventHandler]
    public async Task GetPagedListAsync(GetConversationPagedListQuery query, CancellationToken ct = default)
    {
        using (conversations.BeginAsNoTracking())
        {
            var keyword = query.Keyword;
            var (total, list) = await conversations.GetPagedListAsync(query.Paging,
                x => x.CreatedBy == UserId && (keyword == null || x.Title.Contains(keyword)), ct);

            var items = list.Adapt<List<ConversationItemDto>>();
            var conversationIds = list.Select(x => x.Id).ToList();

            using (messages.BeginAsNoTracking())
            {
                var pending = (await messages.ToListAsync(
                        messages.GetQueryable()
                            .Where(x => conversationIds.Contains(x.ConversationId) && x.Status == ConversationMessageStatus.WaitingApproval)
                            .Select(x => x.ConversationId), ct))
                    .ToHashSet();

                foreach (var item in items)
                {
                    item.HasPendingApproval = pending.Contains(item.Id);
                }
            }

            query.Result = new PagedResultDto<ConversationItemDto>(total, items);
        }
    }

    [LocalEventHandler]
    public async Task GetDetailAsync(GetConversationDetailQuery query, CancellationToken ct = default)
    {
        using (conversations.BeginAsNoTracking())
        using (messages.BeginAsNoTracking())
        using (events.BeginAsNoTracking())
        {
            var conversation = (await conversations.ToListAsync(conversations.GetQueryable().Where(x => x.Id == query.Id), ct))
                .FirstOrDefault(x => x.CreatedBy == UserId);
            if (conversation is null)
            {
                return;
            }

            var detail = conversation.Adapt<ConversationDetailDto>();
            var messageList = await messages.ToListAsync(
                messages.GetQueryable()
                    .Where(x => x.ConversationId == conversation.Id && x.SupersededByMessageId == null)
                    .OrderBy(x => x.Sequence), ct);
            var messageItems = messageList.Adapt<List<ConversationMessageItemDto>>();

            var eventList = await events.ToListAsync(
                events.GetQueryable()
                    .Where(x => messageList.Select(m => m.Id).ToList().Contains(x.ConversationMessageId))
                    .OrderBy(x => x.ConversationMessageId)
                    .ThenBy(x => x.Sequence), ct);
            // 事件里的内容是多态的 AIContent，直接引用实体上的列表：按声明类型逐个复制会丢掉文字、文件这些具体类型
            var eventItems = eventList.Select(x => new ConversationMessageEventItemDto
            {
                Sequence = x.Sequence,
                Role = x.Role.Value,
                Contents = x.Contents,
                Duration = x.Duration,
            }).ToList();

            // 事件按所属消息分组
            var eventsByMessage = messageList.ToDictionary(x => x.Id, _ => new List<ConversationMessageEventItemDto>());
            for (var i = 0; i < eventItems.Count; i++)
            {
                eventsByMessage[eventList[i].ConversationMessageId].Add(eventItems[i]);
            }

            foreach (var (message, item) in messageList.Zip(messageItems))
            {
                item.Events = eventsByMessage[message.Id];
            }

            detail.Messages = messageItems;
            query.Result = detail;
        }
    }
}
