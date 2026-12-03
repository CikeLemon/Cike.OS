using System.Linq.Expressions;

namespace Cike.OS.Application.Tools.Validators;

public class UpdateToolDtoValidator : AbstractValidator<UpdateToolDto>
{
    public UpdateToolDtoValidator()
    {
        RuleFor(x => x.Type).IsInEnum();

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("名称不能为空。")
            .MaximumLength(64).WithMessage("名称不能超过 64 个字符。");

        RuleFor(x => x.Description).MaximumLength(512).WithMessage("描述不能超过 512 个字符。");
        RuleFor(x => x.Setting).NotNull().WithMessage("工具设置不能为空。");

        ToolSettingRules.Apply(this, x => x.Type, x => x.Setting);
        ToolParameterRules.Apply(this, x => x.Parameters);
    }
}
