using Cike.OS.Application.ConversationMessages.Queries;
using Cike.OS.Application.Contracts.Conversations.Dtos;

namespace Cike.OS.Application.ConversationMessages;

public class ConversationMessageQueryHandler(
    IReadOnlyRepository<ConversationMessage, long> messages,
    IReadOnlyRepository<Conversation, long> conversations,
    IReadOnlyRepository<ConversationMessageEvent, long> events,
    ICurrentUser currentUser)
{
    private long UserId => currentUser.GetUserId();

    [LocalEventHandler]
    public async Task GetEventsAsync(GetMessageEventsQuery query, CancellationToken ct = default)
    {
        using (messages.BeginAsNoTracking())
        using (conversations.BeginAsNoTracking())
        using (events.BeginAsNoTracking())
        {
            var message = await messages.FindAsync(query.Id, ct);
            if (message is null || await conversations.GetCountAsync(x => x.Id == message.ConversationId && x.CreatedBy == UserId, ct) == 0)
            {
                return;
            }

            var list = await events.ToListAsync(
                events.GetQueryable().Where(x => x.ConversationMessageId == message.Id).OrderBy(x => x.Sequence), ct);
            // 事件里的内容是多态的 AIContent，直接引用实体上的列表：按声明类型逐个复制会丢掉文字、文件这些具体类型
            query.Result = list.Select(x => new ConversationMessageEventItemDto
            {
                Sequence = x.Sequence,
                Role = x.Role.Value,
                Contents = x.Contents,
                Duration = x.Duration,
            }).ToList();
            query.Status = message.Status;
        }
    }
}
