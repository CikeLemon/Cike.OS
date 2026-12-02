using Cike.OS.Application.Contracts.Memories.Dtos;
using Cike.OS.Domain.Shared.Enums;
using FluentValidation;

namespace Cike.OS.Application.Memories.Validators;

public class CreateMemoryEntryDtoValidator : AbstractValidator<CreateMemoryEntryDto>
{
    public const int MaxContentLength = 2000;

    public CreateMemoryEntryDtoValidator()
    {
        RuleFor(x => x.AgentId)
            .GreaterThan(0).WithMessage("请选择所属 Agent。");

        RuleFor(x => x.Type)
            .IsInEnum().WithMessage("记忆类型不合法。");

        RuleFor(x => x.Content)
            .NotEmpty().WithMessage("请填写内容。")
            .MaximumLength(MaxContentLength).WithMessage($"内容不能超过 {MaxContentLength} 个字符。");
    }
}
