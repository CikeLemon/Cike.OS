using Cike.OS.Application.Conversations.Commands;
using Cike.OS.Application.Conversations.Runtime;
using Cike.OS.Runtime;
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
        command.Result = sendMessageCommand.Result;
    }

    [LocalEventHandler]
    public async Task SendAsync(SendMessageCommand command, CancellationToken cancellationToken = default)
    {
        var conversation = await FindOwnedAsync(command.ConversationId, cancellationToken);

        // 上一条回复还没结束（进行中或等待确认）时不能再发新消息：否则两条消息的事件会交错，重放顺序不可确定
        if (await messages.GetCountAsync(x => x.ConversationId == conversation.Id
                && (x.Status == ConversationMessageStatus.InProgress || x.Status == ConversationMessageStatus.WaitingApproval), cancellationToken) > 0)
        {
            throw new UserFriendlyException("上一条回复还没结束，请等它完成后再发送。");
        }

        var dto = command.Dto;
        var referencedFiles = await ValidateAsync(dto, cancellationToken);

        var message = ConversationMessage.Create(conversation.Id, dto.ModelProviderId, dto.ModelName);
        await messages.InsertAsync(message, cancellationToken: cancellationToken);

        // 关联引用到的会话文件：补上所属会话与消息（新会话时文件先于会话上传，会话 Id 到这里才能补）
        foreach (var file in referencedFiles)
        {
            file.UpdateConversationId(conversation.Id);
            file.UpdateConversationMessageId(message.Id);
        }
        await fileRepository.UpdateManyAsync(referencedFiles, cancellationToken: cancellationToken);

        // 用户这一轮的输入原样存成第一个事件：文件保留引用（HostedFileContent），交给模型时才解析
        await events.InsertAsync(ConversationMessageEvent.Create(message.Id, ChatRole.User, dto.Contents), cancellationToken: cancellationToken);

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
        // 带了会话 Id 就先确认这个会话属于当前用户，再挂上去
        if (command.ConversationId.HasValue)
        {
            await FindOwnedAsync(command.ConversationId.Value, cancellationToken);
        }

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

    private async Task<List<ConversationFile>> ValidateAsync(SendMessageDto dto, CancellationToken ct)
    {
        var model = (await modelProviderCacheServices.GetAsync(dto.ModelProviderId))?.Models.FirstOrDefault(e => e.Name == dto.ModelName)
            ?? throw new UserFriendlyException("所选的模型不存在，请重新选择。");

        // 引用到的会话文件：FileId 必须都能查到、且属于当前用户（租户过滤不够，同一租户下可能有多个用户）
        var userId = currentUser.GetLongId();
        var fileIds = dto.Contents.OfType<HostedFileContent>()
            .Where(x => long.TryParse(x.FileId, out _))
            .Select(x => long.Parse(x.FileId!))
            .Distinct()
            .ToList();
        var files = fileIds.Count == 0
            ? []
            : await fileRepository.GetListAsync(x => fileIds.Contains(x.Id) && x.CreatedBy == userId, cancellationToken: ct);
        if (files.Count != fileIds.Count)
        {
            throw new UserFriendlyException("引用的文件不存在，请重新上传。");
        }

        if (!model.SupportsImages && files.Any(x => x.MimeType.StartsWith("image/", StringComparison.OrdinalIgnoreCase)))
        {
            throw new UserFriendlyException("所选的模型不支持图片，请更换模型或移除图片。");
        }

        return files;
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

        return dto.Contents.OfType<HostedFileContent>().Select(x => x.Name).FirstOrDefault(x => !string.IsNullOrWhiteSpace(x)) ?? "新对话";
    }
}
