using Cike.OS.Application.Conversations.Commands;
using Cike.OS.Application.Conversations.Runtime;
using Cike.OS.Application.FileStorages;
using Cike.Security.Extensions;
using Cike.Uow;

namespace Cike.OS.Application.Conversations;

/// <summary>
/// 会话的写用例。创建会话与发送消息共用同一段发送逻辑：保存文件、建助手消息、把用户输入存为第一个事件，
/// 再交给后台处理。
/// </summary>
public class ConversationCommandHandler(
    IRepository<Conversation, long> conversations,
    IRepository<ConversationMessage, long> messages,
    IRepository<ConversationMessageEvent, long> events,
    IRepository<ConversationFile, long> fileRepository,
    ICacheService<ModelProviderCacheModel> modelProviderCacheServices,
    IFileStorage fileStorage,
    ILocalEventBus eventBus,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser)
{
    [LocalEventHandler]
    public async Task CreateAsync(CreateConversationCommand command, CancellationToken ct = default)
    {
        var dto = command.Dto;
        await ValidateAsync(dto, ct);

        var conversation = Conversation.Create(TitleOf(dto));
        await conversations.InsertAsync(conversation, cancellationToken: ct);
        await unitOfWork.CommitAsync(cancellationToken: ct);

        var sendMessageCommand = new SendMessageCommand(conversation.Id, dto);
        await eventBus.PublishAsync(sendMessageCommand);
    }

    [LocalEventHandler]
    public async Task SendAsync(SendMessageCommand command, CancellationToken cancellationToken = default)
    {
        var conversation = await FindOwnedAsync(command.ConversationId, cancellationToken);
        var dto = command.Dto;
        await ValidateAsync(dto, cancellationToken);

        var message = ConversationMessage.Create(conversation.Id, dto.ModelProviderId, dto.ModelName);
        await messages.InsertAsync(message, cancellationToken: cancellationToken);

        // 更新文件
        var conversationFileIds = dto.Contents
            .Where(e => e is HostedFileContent hostedFileContent && long.TryParse(hostedFileContent.FileId, out var fileId))
            .Select(e => long.Parse((e as HostedFileContent)!.FileId));
        var conversationFiles = await fileRepository.GetListAsync(e => conversationFileIds.Contains(e.Id), cancellationToken: cancellationToken);
        conversationFiles.ForEach(e => e.UpdateConversationMessageId(message.Id));
        await fileRepository.UpdateManyAsync(conversationFiles);


        //await events.InsertAsync(ConversationMessageEvent.Create(message.Id, 1, ChatRole.User, contents), cancellationToken: ct);

        await eventBus.PublishAsync(new ProcessMessageEvent(message.TenantId, message.Id), cancellationToken);
        command.Result = new SendMessageResultDto { ConversationId = conversation.Id, MessageId = message.Id };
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

        var conversationFiles = await fileRepository.GetListAsync(x => x.ConversationId == conversation.Id, "Id asc", ct);
        await fileRepository.DeleteManyAsync(conversationFiles, cancellationToken: ct);

        var conversationMessages = await messages.GetListAsync(x => x.ConversationId == conversation.Id, "Id asc", ct);
        await messages.DeleteManyAsync(conversationMessages, cancellationToken: ct);

        await conversations.DeleteAsync(conversation, cancellationToken: ct);

        // 磁盘上的文件等事务提交后再删：放到后台事件里，不在这里做不可逆的操作
        await eventBus.PublishAsync(new ConversationDeletedEvent(conversationFiles.Select(x => x.StoragePath).ToList()), ct);
    }

    [LocalEventHandler]
    public async Task UploadFileAsync(UploadConversationFileCommand command, CancellationToken cancellationToken = default)
    {
        var files = new List<ConversationFile>();
        foreach (var item in command.Files)
        {
            using var fileStream = item.OpenReadStream();
            var filePath = await fileStorage.SaveAsync(fileStream, cancellationToken);
            var conversationFile = ConversationFile.Create(item.FileName, fileStream.Length, item.ContentType, filePath);
            if (command.ConversationId.HasValue)
            {
                conversationFile.UpdateConversationId(command.ConversationId.Value);
            }
            files.Add(conversationFile);
        }
        await fileRepository.InsertManyAsync(files, cancellationToken: cancellationToken);

        command.Result = files.Adapt<List<ConversationFileDto>>();
    }

    private async Task ValidateAsync(SendMessageDto dto, CancellationToken ct)
    {
        var model = (await modelProviderCacheServices.GetAsync(dto.ModelProviderId))?.Models.FirstOrDefault(e => e.Name == dto.ModelName);

        if (model is null)
        {
            throw new UserFriendlyException("所选的模型不存在，请重新选择。");
        }
    }

    private async Task<Conversation> FindOwnedAsync(long id, CancellationToken ct)
    {
        var conversation = await conversations.GetAsync(id, ct);
        return conversation is null || conversation.CreatedBy != currentUser.GetLongId()
            ? throw new UserFriendlyException("会话不存在。")
            : conversation;
    }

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
