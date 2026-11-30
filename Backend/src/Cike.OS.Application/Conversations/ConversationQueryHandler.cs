using Cike.Contracts.EntityDtos;
using Cike.Data.Domain.Repositories;
using Cike.EventBus.Local;
using Cike.OS.Application.Conversations.Queries;
using Cike.OS.Application.Contracts.Conversations.Dtos;
using Cike.OS.Runtime;
using Mapster;
using Cike.Security;

namespace Cike.OS.Application.Conversations;

/// <summary>会话读侧：列表用专门投影（Agent 名批量回填），历史按轮次向上翻页并回填消息里的文件信息。</summary>
public class ConversationQueryHandler(
    IReadOnlyRepository<Conversation, long> conversationRepository,
    IReadOnlyRepository<ConversationMessage, long> messageRepository,
    IReadOnlyRepository<ConversationFile, long> fileRepository,
    IReadOnlyRepository<AgentEntity, long> agentRepository,
    ICurrentUser currentUser,
    ConversationCommandHandler commandHandler)
{
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;

    [LocalEventHandler]
    public async Task GetPagedListAsync(GetConversationPagedListQuery query, CancellationToken cancellationToken = default)
    {
        var conversations = await conversationRepository.GetPagedListAsync(query.Paging, null, cancellationToken);
        var items = conversations.Items.Adapt<List<ConversationItemDto>>();

        var agentIds = items.Select(x => x.AgentId).Distinct().ToList();
        using var _ = agentRepository.BeginAsNoTracking();
        var agentNames = (await agentRepository.GetListAsync(x => agentIds.Contains(x.Id), cancellationToken: cancellationToken))
            .ToDictionary(x => x.Id, x => x.Name);
        foreach (var item in items)
        {
            item.AgentName = agentNames.GetValueOrDefault(item.AgentId, ConversationCommandHandler.DeletedAgentName);
        }

        query.Result = new PagedResultDto<ConversationItemDto>(conversations.Total, items);
    }

    [LocalEventHandler]
    public async Task GetMessagesAsync(GetConversationMessagesQuery query, CancellationToken cancellationToken = default)
    {
        var pageSize = query.PageSize <= 0 ? DefaultPageSize : Math.Min(query.PageSize, MaxPageSize);

        Conversation? conversation;
        using (conversationRepository.BeginAsNoTracking())
        {
            conversation = (await conversationRepository.GetListAsync(x => x.Id == query.ConversationId, cancellationToken: cancellationToken)).FirstOrDefault();
        }

        if (conversation == null)
        {
            query.Result = null;
            return;
        }

        // 打开会话即预热该 Agent 的工具连接（后台，不阻塞历史返回）
        commandHandler.WarmTools(conversation, currentUser.Id);

        List<ConversationMessage> turns;
        using (messageRepository.BeginAsNoTracking())
        {
            var window = messageRepository.WithDetails(x => x.Events)
                .Where(x => x.ConversationId == conversation.Id && (query.Before == null || x.Sequence < query.Before));
            turns = await messageRepository.ToListAsync(window.OrderByDescending(x => x.Sequence).Take(pageSize), cancellationToken);
        }

        turns.Reverse();
        var items = turns.Adapt<List<ConversationMessageItemDto>>();
        foreach (var (turn, item) in turns.Zip(items))
        {
            item.Events = turn.Events.OrderBy(x => x.Sequence).Adapt<List<ConversationMessageEventItemDto>>();
            // Contents 是 M.E.AI 多态内容，Adapt 会把它拍成基类实例：逐条按引用带出
            foreach (var (@event, eventItem) in turn.Events.OrderBy(x => x.Sequence).Zip(item.Events))
            {
                eventItem.Contents = @event.Contents;
            }
        }

        await FillFilesAsync(items, cancellationToken);
        query.Result = items;
    }

    /// <summary>把消息里的 cikefile 引用回填成文件卡片信息（一次批量取回）。</summary>
    private async Task FillFilesAsync(List<ConversationMessageItemDto> items, CancellationToken cancellationToken)
    {
        var fileIds = new HashSet<long>();
        foreach (var content in items.SelectMany(x => x.Events).SelectMany(x => x.Contents))
        {
            if (ContentHydrator.TryGetFileId(content, out var fileId))
            {
                fileIds.Add(fileId);
            }
        }

        if (fileIds.Count == 0)
        {
            return;
        }

        var ids = fileIds.ToList();
        List<ConversationFile> files;
        using (fileRepository.BeginAsNoTracking())
        {
            files = await fileRepository.GetListAsync(x => ids.Contains(x.Id), cancellationToken: cancellationToken);
        }

        var filesById = files.ToDictionary(x => x.Id);
        foreach (var item in items.SelectMany(x => x.Events))
        {
            foreach (var content in item.Contents)
            {
                if (ContentHydrator.TryGetFileId(content, out var fileId) && filesById.TryGetValue(fileId, out var file))
                {
                    item.Files.Add(new ConversationFileItemDto { FileId = file.Id, Name = file.Name, MimeType = file.MimeType, Size = file.Size });
                }
            }
        }
    }
}
