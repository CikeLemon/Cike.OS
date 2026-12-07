using Cike.OS.Application.Contracts.Memories.Dtos;

namespace Cike.OS.Application.Memories.Validators;

public class UpdateMemoryEntryDtoValidator : AbstractValidator<UpdateMemoryEntryDto>
{
    public UpdateMemoryEntryDtoValidator()
    {
        RuleFor(x => x.Type).IsInEnum().WithMessage("记忆类型不合法。");

        RuleFor(x => x.Content)
            .NotEmpty().WithMessage("内容不能为空。")
            .MaximumLength(2000).WithMessage("内容不能超过 2000 个字符。");
    }
}