using Cike.OS.Application.Contracts.Conversations.Dtos;
using Microsoft.Extensions.AI;

namespace Cike.OS.Application.Conversations.Validators;

public class SendMessageDtoValidator : AbstractValidator<SendMessageDto>
{
    public SendMessageDtoValidator()
    {
        RuleFor(x => x.Contents)
            .NotEmpty().WithMessage("消息内容不能为空。")
            .Must(x => x.Any(c => (c is TextContent text && !string.IsNullOrWhiteSpace(text.Text)) || c is DataContent))
            .WithMessage("消息至少要包含一段文字或一个文件。");

        RuleFor(x => x.ModelProviderId).GreaterThan(0).WithMessage("请选择模型提供方。");

        RuleFor(x => x.ModelName)
            .NotEmpty().WithMessage("请选择模型。")
            .MaximumLength(128).WithMessage("模型名称不能超过 128 个字符。");

        RuleFor(x => x.RegenerateMessageId).GreaterThan(0).When(x => x.RegenerateMessageId.HasValue).WithMessage("被取代的消息不合法。");
    }
}