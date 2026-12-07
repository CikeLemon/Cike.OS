using Cike.OS.Application.Contracts.ConversationMessages.Dtos;

namespace Cike.OS.Application.ConversationMessages.Validators;

public class DecideToolCallDtoValidator : AbstractValidator<DecideToolCallDto>
{
    public DecideToolCallDtoValidator()
    {
        RuleFor(x => x.CallId).NotEmpty().WithMessage("缺少要确认的工具调用。");
    }
}