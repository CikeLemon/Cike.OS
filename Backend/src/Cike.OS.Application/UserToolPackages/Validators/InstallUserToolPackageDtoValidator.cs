namespace Cike.OS.Application.UserToolPackages.Validators;

public class InstallUserToolPackageDtoValidator : AbstractValidator<InstallUserToolPackageDto>
{
    public InstallUserToolPackageDtoValidator()
    {
        RuleFor(x => x.ToolPackageId).GreaterThan(0).WithMessage("请选择要安装的工具包。");

        RuleFor(x => x.Tools)
            .Must(tools => tools.Select(x => x.ToolId).Distinct().Count() == tools.Count)
            .WithMessage("同一个工具的参数值重复提交。");

        RuleForEach(x => x.Tools).SetValidator(new InstallUserToolValuesDtoValidator());
    }
}
