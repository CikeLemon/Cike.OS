using Cike.OS.Application.Contracts.Conversations.Dtos;
using FluentValidation;

namespace Cike.OS.Application.Conversations.Validators;

public class CreateConversationDtoValidator : AbstractValidator<CreateConversationDto>
{
    public CreateConversationDtoValidator()
    {
        RuleFor(x => x.AgentId).GreaterThan(0).WithMessage("请选择 Agent");
        Include(new SendConversationMessageDtoValidator());
    }
}