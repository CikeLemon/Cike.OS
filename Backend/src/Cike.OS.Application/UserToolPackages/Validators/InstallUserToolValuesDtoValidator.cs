namespace Cike.OS.Application.UserToolPackages.Validators;

public class InstallUserToolValuesDtoValidator : AbstractValidator<InstallUserToolValuesDto>
{
    public InstallUserToolValuesDtoValidator()
    {
        RuleFor(x => x.ToolId).GreaterThan(0).WithMessage("工具不合法。");

        RuleFor(x => x.Values.Keys)
            .Must(codes => codes.All(code => !string.IsNullOrWhiteSpace(code)))
            .WithMessage("参数编码不能为空。");
    }
}
