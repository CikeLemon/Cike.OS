namespace Cike.OS.Application.Tools.Validators;

public static class ToolParameterRules
{
    public static void Apply<T>(AbstractValidator<T> validator, Expression<Func<T, IEnumerable<ToolParameterDefinition>>> parameters)
        where T : class
    {
        validator.RuleFor(parameters).Must(HasDistinctCodes).WithMessage("参数编码不能重复。");
        validator.RuleForEach(parameters).ChildRules(parameter =>
        {
            parameter.RuleFor(x => x.Code)
                .NotEmpty().WithMessage("参数编码不能为空。")
                .MaximumLength(64).WithMessage("参数编码不能超过 64 个字符。");
            parameter.RuleFor(x => x.Name)
                .NotEmpty().WithMessage("参数名称不能为空。")
                .MaximumLength(64).WithMessage("参数名称不能超过 64 个字符。");
            parameter.RuleFor(x => x.Description).MaximumLength(512).WithMessage("参数描述不能超过 512 个字符。");
        });
    }

    private static bool HasDistinctCodes(IEnumerable<ToolParameterDefinition> parameters)
    {
        var codes = parameters.Select(x => x.Code).ToList();
        return codes.Distinct().Count() == codes.Count;
    }
}
