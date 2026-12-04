namespace Cike.OS.Application.UserTools.Validators;

public class UpdateUserToolDtoValidator : AbstractValidator<UpdateUserToolDto>
{
    public UpdateUserToolDtoValidator()
    {
        RuleFor(x => x.Values.Keys)
            .Must(codes => codes.All(code => !string.IsNullOrWhiteSpace(code)))
            .WithMessage("参数编码不能为空。");
    }
}
