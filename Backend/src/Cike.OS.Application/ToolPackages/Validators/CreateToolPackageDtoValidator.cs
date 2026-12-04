using Cike.OS.Application.Tools;

namespace Cike.OS.Application.ToolPackages.Validators;

public class CreateToolPackageDtoValidator : AbstractValidator<CreateToolPackageDto>
{
    public CreateToolPackageDtoValidator()
    {
        RuleFor(x => x.Code)
            .NotEmpty().WithMessage("编码不能为空。")
            .MaximumLength(64).WithMessage("编码不能超过 64 个字符。")
            .Must(ToolCodeRules.IsValid).WithMessage("编码不能包含路径分隔符或非法文件名字符。");

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("名称不能为空。")
            .MaximumLength(64).WithMessage("名称不能超过 64 个字符。");

        RuleFor(x => x.Description).MaximumLength(512).WithMessage("描述不能超过 512 个字符。");
        RuleFor(x => x.Icon).MaximumLength(64).WithMessage("图标名不能超过 64 个字符。");
    }
}
