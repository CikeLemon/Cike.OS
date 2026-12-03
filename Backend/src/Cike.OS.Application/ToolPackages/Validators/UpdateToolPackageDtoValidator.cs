namespace Cike.OS.Application.ToolPackages.Validators;

public class UpdateToolPackageDtoValidator : AbstractValidator<UpdateToolPackageDto>
{
    public UpdateToolPackageDtoValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("名称不能为空。")
            .MaximumLength(64).WithMessage("名称不能超过 64 个字符。");

        RuleFor(x => x.Description).MaximumLength(512).WithMessage("描述不能超过 512 个字符。");
        RuleFor(x => x.Icon).MaximumLength(64).WithMessage("图标名不能超过 64 个字符。");
    }
}
