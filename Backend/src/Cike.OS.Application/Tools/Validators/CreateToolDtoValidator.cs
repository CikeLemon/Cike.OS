using System.Linq.Expressions;

namespace Cike.OS.Application.Tools.Validators;

public class CreateToolDtoValidator : AbstractValidator<CreateToolDto>
{
    public CreateToolDtoValidator()
    {
        RuleFor(x => x.ToolPackageId).GreaterThan(0).WithMessage("请选择所属工具包。");

        RuleFor(x => x.Code)
            .NotEmpty().WithMessage("编码不能为空。")
            .MaximumLength(64).WithMessage("编码不能超过 64 个字符。")
            .Must(ToolCodeRules.IsValid).WithMessage("编码不能包含路径分隔符或非法文件名字符。");

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("名称不能为空。")
            .MaximumLength(64).WithMessage("名称不能超过 64 个字符。");

        RuleFor(x => x.Description).MaximumLength(512).WithMessage("描述不能超过 512 个字符。");
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.Setting).NotNull().WithMessage("工具设置不能为空。");

        ToolSettingRules.Apply(this, x => x.Type, x => x.Setting);
        ToolParameterRules.Apply(this, x => x.Parameters);
    }
}
