using Cike.Contracts.EntityDtos;

namespace Cike.OS.Application.Contracts.Conversations.Dtos;

/// <summary>轮次里的一条消息：内容多态直出（文本 / 图片引用 / 工具调用 / 工具结果 / 思考），图片引用回填文件信息。</summary>
public class ConversationMessageEventItemDto : AuditedEntityDto<long>
{
    public int Sequence { get; set; }

    public ChatRole Role { get; set; }

    public IList<AIContent> Contents { get; set; } = [];

    public int? Duration { get; set; }

    public List<ConversationFileItemDto> Files { get; set; } = [];
}