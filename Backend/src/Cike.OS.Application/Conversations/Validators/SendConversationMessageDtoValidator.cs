using Cike.OS.Application.Contracts.Conversations.Dtos;
using FluentValidation;

namespace Cike.OS.Application.Conversations.Validators;

/// <summary>发送消息的输入校验（规则已逐条经用户确认）；文件归属、模型是否存在由 Handler 查库裁决。</summary>
public class SendConversationMessageDtoValidator : AbstractValidator<SendConversationMessageDto>
{
    public const int MaxTextLength = 20000;
    public const int MaxFilesPerMessage = 20;

    public SendConversationMessageDtoValidator()
    {
        RuleFor(x => x.Text)
            .MaximumLength(MaxTextLength).WithMessage($"消息不能超过 {MaxTextLength} 个字符");

        RuleFor(x => x.Text)
            .Must((dto, _) => !string.IsNullOrWhiteSpace(dto.Text) || dto.FileIds is { Count: > 0 })
            .WithMessage("消息内容与文件至少提供一项");

        RuleFor(x => x.FileIds)
            .Must(ids => ids == null || ids.Count < MaxFilesPerMessage).WithMessage($"每条消息最多 {MaxFilesPerMessage - 1} 个文件")
            .Must(ids => ids == null || ids.All(id => id > 0)).WithMessage("文件 Id 不合法")
            .Must(ids => ids == null || ids.Distinct().Count() == ids.Count).WithMessage("文件不能重复");

        RuleFor(x => x.ModelProviderId)
            .GreaterThan(0).WithMessage("请选择模型提供方");

        RuleFor(x => x.ModelName)
            .NotEmpty().WithMessage("请选择模型");

        RuleFor(x => x.ReasoningEffort)
            .IsInEnum().When(x => x.ReasoningEffort != null).WithMessage("思考强度不合法");
    }
}