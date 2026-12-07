using Cike.OS.Application.Conversations.Commands;
using Cike.OS.Application.Conversations.Runtime;
using Cike.OS.Runtime;
using Microsoft.Extensions.AI;

namespace Cike.OS.Application.Conversations;

/// <summary>
/// 会话的写用例。创建会话与发送消息共用同一段发送逻辑：保存文件、建助手消息、把用户输入存为第一个事件，
/// 再交给后台处理。
/// </summary>
public class ConversationCommandHandler(
    IRepository<Conversation, long> conversations,
    IRepository<ConversationMessage, long> messages,
    IRepository<ConversationMessageEvent, long> events,
    IRepository<ConversationFile, long> files,
    IReadOnlyRepository<ModelProvider, long> modelProviders,
    IConversationFileStorage fileStorage,
    ILocalEventBus eventBus,
    ICurrentUser currentUser)
{
    private string UserId => currentUser.Id ?? throw new UserFriendlyException("当前没有登录用户。");

    [LocalEventHandler]
    public async Task CreateAsync(CreateConversationCommand command, CancellationToken ct = default)
    {
        var dto = command.Dto;
        await ValidateAsync(dto, ct);

        var conversation = Conversation.Create(UserId, TitleOf(dto));
        await conversations.InsertAsync(conversation, cancellationToken: ct);
        command.Result = await SendAsync(conversation, dto, ct);
    }

    [LocalEventHandler]
    public async Task SendAsync(SendMessageCommand command, CancellationToken ct = default)
    {
        var conversation = await FindOwnedAsync(command.ConversationId, ct);
        var dto = command.Dto;
        await ValidateAsync(dto, ct);

        if (await messages.GetCountAsync(x => x.ConversationId == conversation.Id
                && (x.Status == ConversationMessageStatus.InProgress || x.Status == ConversationMessageStatus.WaitingApproval), ct) > 0)
        {
            throw new UserFriendlyException("上一条回复还没结束，请等它结束或先处理等待确认的工具调用。");
        }

        command.Result = await SendAsync(conversation, dto, ct);
    }

    [LocalEventHandler]
    public async Task UpdateAsync(UpdateConversationCommand command, CancellationToken ct = default)
    {
        var conversation = await FindOwnedAsync(command.Id, ct);
        conversation.Rename(command.Dto.Title);
        await conversations.UpdateAsync(conversation, cancellationToken: ct);
    }

    [LocalEventHandler]
    public async Task DeleteAsync(DeleteConversationCommand command, CancellationToken ct = default)
    {
        var conversation = await FindOwnedAsync(command.Id, ct);

        var conversationFiles = await files.GetListAsync(x => x.ConversationId == conversation.Id, "Id asc", ct);
        await files.DeleteManyAsync(conversationFiles, cancellationToken: ct);

        var conversationMessages = await messages.GetListAsync(x => x.ConversationId == conversation.Id, "Id asc", ct);
        await messages.DeleteManyAsync(conversationMessages, cancellationToken: ct);

        await conversations.DeleteAsync(conversation, cancellationToken: ct);

        // 磁盘上的文件等事务提交后再删：放到后台事件里，不在这里做不可逆的操作
        await eventBus.PublishAsync(new ConversationDeletedEvent(conversationFiles.Select(x => x.StoragePath).ToList()), ct);
    }

    /// <summary>发送一条消息：建助手消息，把文件存盘并把用户输入存为第一个事件，然后交给后台处理。</summary>
    private async Task<SendMessageResultDto> SendAsync(Conversation conversation, SendMessageDto dto, CancellationToken ct)
    {
        // 先把会失败的检查做完，再写磁盘和数据库，免得中途失败留下没人管的文件

        // 调用方也可以直接带文件地址（例如重新生成时原样带回已上传的文件）：只认这个会话里确实保存过的文件
        var referenced = new List<string>();
        foreach (var uri in dto.Contents.OfType<UriContent>())
        {
            if (!fileStorage.TryParseStoragePath(uri.Uri.OriginalString, out var storagePath))
            {
                throw new UserFriendlyException("消息里引用的文件地址无效。");
            }

            referenced.Add(storagePath);
        }

        if (referenced.Count > 0
            && await files.GetCountAsync(x => x.ConversationId == conversation.Id && referenced.Contains(x.StoragePath), ct) != referenced.Count)
        {
            throw new UserFriendlyException("消息里引用的文件不存在。");
        }

        ConversationMessage? oldMessage = null;
        if (dto.RegenerateMessageId is { } oldMessageId)
        {
            oldMessage = await messages.FindAsync(oldMessageId, ct);
            if (oldMessage is null || oldMessage.ConversationId != conversation.Id)
            {
                throw new UserFriendlyException("要重新生成的消息不在这个会话里。");
            }
        }

        var lastSequence = await messages.ToListAsync(
            messages.GetQueryable().Where(x => x.ConversationId == conversation.Id).Select(x => (long?)x.Sequence), ct);
        var message = ConversationMessage.Create(conversation.Id, (lastSequence.Max() ?? 0L) + 1L, dto.ModelProviderId, dto.ModelName);
        await messages.InsertAsync(message, cancellationToken: ct);

        var contents = new List<AIContent>();
        var savedFiles = new List<ConversationFile>();
        foreach (var content in dto.Contents)
        {
            if (content is not DataContent data)
            {
                contents.Add(content);
                continue;
            }

            var stored = await fileStorage.SaveAsync(message.TenantId, data, ct);
            savedFiles.Add(ConversationFile.Create(conversation.Id, message.Id, stored.Name, stored.Size, stored.MimeType, stored.StoragePath));
            contents.Add(new UriContent(stored.AccessUri, stored.MimeType)
            {
                AdditionalProperties = new AdditionalPropertiesDictionary { ["filename"] = stored.Name },
            });
        }

        if (savedFiles.Count > 0)
        {
            await files.InsertManyAsync(savedFiles, cancellationToken: ct);
        }

        await events.InsertAsync(ConversationMessageEvent.Create(message.Id, 1, ChatRole.User, contents), cancellationToken: ct);

        // 旧的回复保留在库里，但被新的这条取代
        oldMessage?.Supersede(message.Id);
        if (oldMessage is not null)
        {
            await messages.UpdateAsync(oldMessage, cancellationToken: ct);
        }

        await eventBus.PublishAsync(new ProcessMessageEvent(message.TenantId, message.Id), ct);
        return new SendMessageResultDto { ConversationId = conversation.Id, MessageId = message.Id };
    }

    /// <summary>模型必须存在；消息里带图片时模型要支持看图。</summary>
    private async Task ValidateAsync(SendMessageDto dto, CancellationToken ct)
    {
        var provider = (await modelProviders.ToListAsync(
            modelProviders.WithDetails(x => x.Models).Where(x => x.Id == dto.ModelProviderId), ct)).FirstOrDefault();
        var model = provider?.Models.FirstOrDefault(x => x.Name == dto.ModelName);

        if (model is null)
        {
            throw new UserFriendlyException("所选的模型不存在，请重新选择。");
        }

        // 首次发送时文件是 DataContent；重新生成时原样带上已保存的 UriContent，两种都要看是不是图片
        var hasImage = dto.Contents.Any(x =>
            (x is DataContent data && IsImage(data.MediaType)) || (x is UriContent uri && IsImage(uri.MediaType)));
        if (hasImage && !model.SupportsImages)
        {
            throw new UserFriendlyException($"模型「{model.Name}」不支持图片，请换一个支持图片的模型或去掉图片。");
        }
    }

    private static bool IsImage(string? mediaType) => mediaType?.StartsWith("image/", StringComparison.OrdinalIgnoreCase) == true;

    private async Task<Conversation> FindOwnedAsync(long id, CancellationToken ct)
    {
        var conversation = await conversations.GetAsync(id, ct);
        return conversation is null || conversation.UserId != UserId
            ? throw new UserFriendlyException("会话不存在。")
            : conversation;
    }

    /// <summary>会话标题取第一条消息的文字；只有文件时取第一个文件名。</summary>
    private static string TitleOf(SendMessageDto dto)
    {
        var text = dto.Contents.OfType<TextContent>().Select(x => x.Text).FirstOrDefault(x => !string.IsNullOrWhiteSpace(x));
        if (text is not null)
        {
            var singleLine = text.ReplaceLineEndings(" ");
            return singleLine.Length > 50 ? singleLine[..50] : singleLine;
        }

        return dto.Contents.OfType<DataContent>().Select(x => x.Name).FirstOrDefault(x => !string.IsNullOrWhiteSpace(x)) ?? "新对话";
    }
}
