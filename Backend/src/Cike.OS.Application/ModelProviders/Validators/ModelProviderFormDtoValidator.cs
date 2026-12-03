namespace Cike.OS.Application.ModelProviders.Validators;

public abstract class ModelProviderFormDtoValidator<T> : ModelProviderConnectionDtoValidator<T>
    where T : IModelProviderForm
{
    protected ModelProviderFormDtoValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("名称不能为空。")
            .MaximumLength(64).WithMessage("名称不能超过 64 个字符。");

        RuleFor(x => x.Models).Must(HasDistinctNames).WithMessage("模型名称不能重复。");
        RuleForEach(x => x.Models).ChildRules(model =>
        {
            model.RuleFor(x => x.Name)
                .NotEmpty().WithMessage("模型名称不能为空。")
                .MaximumLength(128).WithMessage("模型名称不能超过 128 个字符。");
            model.RuleFor(x => x.Description).MaximumLength(512).WithMessage("模型描述不能超过 512 个字符。");
        });
    }

    private static bool HasDistinctNames(List<ModelItemDto> models)
    {
        return models.Select(x => x.Name).Distinct().Count() == models.Count;
    }
}
