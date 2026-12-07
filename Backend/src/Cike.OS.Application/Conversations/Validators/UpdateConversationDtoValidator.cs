using Cike.OS.Application.Contracts.Conversations.Dtos;

namespace Cike.OS.Application.Conversations.Validators;

public class UpdateConversationDtoValidator : AbstractValidator<UpdateConversationDto>
{
    public UpdateConversationDtoValidator()
    {
        RuleFor(x => x.Title)
            .NotEmpty().WithMessage("标题不能为空。")
            .MaximumLength(256).WithMessage("标题不能超过 256 个字符。");
    }
}