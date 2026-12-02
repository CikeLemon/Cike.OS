using Cike.OS.Application.Contracts.Memories.Dtos;
using FluentValidation;

namespace Cike.OS.Application.Memories.Validators;

public class UpdateMemoryEntryDtoValidator : AbstractValidator<UpdateMemoryEntryDto>
{
    public UpdateMemoryEntryDtoValidator()
    {
        RuleFor(x => x.Type)
            .IsInEnum().WithMessage("记忆类型不合法。");

        RuleFor(x => x.Content)
            .NotEmpty().WithMessage("请填写内容。")
            .MaximumLength(CreateMemoryEntryDtoValidator.MaxContentLength).WithMessage($"内容不能超过 {CreateMemoryEntryDtoValidator.MaxContentLength} 个字符。");
    }
}
