using Cike.Cqrs.Commands;
using Cike.OS.Application.Contracts.Conversations.Dtos;

namespace Cike.OS.Application.Conversations.Commands;

/// <summary>上传一个会话文件（任意类型，大小受限），返回 Id 供发送消息时引用。</summary>
public record UploadConversationFileCommand(Stream Content, string FileName, string? ContentType) : Command
{
    public ConversationFileUploadResultDto? Result { get; set; }
}