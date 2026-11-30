using Cike.Data.Domain.Repositories;
using Cike.EventBus.Local;
using Cike.OS.Application.Conversations.Commands;
using Cike.OS.Application.Conversations.Queries;
using Cike.OS.Application.Contracts.Conversations.Dtos;
using Cike.OS.Runtime;
using Cike.Security;
using Microsoft.Extensions.Options;

namespace Cike.OS.Application.Conversations;

/// <summary>会话文件：任意类型、大小受限；落本地磁盘（路径以 Id 命名），只允许上传者读取。</summary>
public class ConversationFileHandler(
    IRepository<ConversationFile, long> fileRepository,
    IConversationFileStorage storage,
    ICurrentUser currentUser,
    IOptions<ConversationFileStorageOptions> options)
{
    private string RequireUserId() => currentUser.Id
        ?? throw new UserFriendlyException("Current user id is required.");

    [LocalEventHandler]
    public async Task UploadAsync(UploadConversationFileCommand command, CancellationToken cancellationToken = default)
    {
        if (command.Content.CanSeek && command.Content.Length <= 0)
        {
            throw new UserFriendlyException("上传的文件为空。");
        }

        if (command.Content.CanSeek && command.Content.Length > options.Value.MaxUploadBytes)
        {
            throw new UserFriendlyException($"文件不能超过 {options.Value.MaxUploadBytes / 1024 / 1024} MB。");
        }

        var file = ConversationFile.Create(
            RequireUserId(),
            Path.GetFileName(command.FileName),
            string.IsNullOrWhiteSpace(command.ContentType) ? "application/octet-stream" : command.ContentType!,
            command.Content.CanSeek ? command.Content.Length : 0);
        await fileRepository.InsertAsync(file, cancellationToken: cancellationToken);

        await using var content = command.Content;
        file.SetStoragePath(await storage.SaveAsync(content, file.TenantId, file.Id, file.Name, cancellationToken));
        await fileRepository.UpdateAsync(file, cancellationToken: cancellationToken);

        command.Result = new ConversationFileUploadResultDto
        {
            FileId = file.Id,
            Name = file.Name,
            MimeType = file.MimeType,
            Size = file.Size,
            Url = $"/api/v1/Conversations/Files/{file.Id}",
        };
    }

    [LocalEventHandler]
    public async Task GetAsync(GetConversationFileQuery query, CancellationToken cancellationToken = default)
    {
        var userId = RequireUserId();
        var files = await fileRepository.GetListAsync(x => x.Id == query.FileId && x.UploaderId == userId, cancellationToken: cancellationToken);
        var file = files.FirstOrDefault();
        query.Result = file == null ? null : new ConversationFileDownloadResult(file.Name, file.MimeType, file.StoragePath);
    }
}
