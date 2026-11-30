using Cike.OS.Application.Contracts.Conversations.Dtos;
using FluentValidation;

namespace Cike.OS.Application.Conversations.Validators;

public class UpdateConversationDtoValidator : AbstractValidator<UpdateConversationDto>
{
    public UpdateConversationDtoValidator()
    {
        RuleFor(x => x.Title)
            .NotEmpty().WithMessage("请填写标题")
            .MaximumLength(128).WithMessage("标题不能超过 128 个字符");
    }
}