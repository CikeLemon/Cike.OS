namespace Cike.OS.Application.ModelProviders.Validators;

public abstract class ModelProviderConnectionDtoValidator<T> : AbstractValidator<T>
    where T : IModelProviderConnection
{
    protected ModelProviderConnectionDtoValidator()
    {
        RuleFor(x => x.Protocol).IsInEnum();

        RuleFor(x => x.BaseUrl)
            .NotEmpty().WithMessage("接入地址不能为空。")
            .MaximumLength(512).WithMessage("接入地址不能超过 512 个字符。")
            .Must(IsHttpUrl).WithMessage("接入地址必须是合法的 http / https 地址。");

        RuleFor(x => x.ApiKey)
            .NotEmpty().WithMessage("密钥不能为空。")
            .MaximumLength(256).WithMessage("密钥不能超过 256 个字符。");

        RuleFor(x => x.Setting).NotNull().WithMessage("协议专属设置不能为空。");
        RuleFor(x => x.Setting).Must(x => x is OpenAIChatCompletionModelProviderSetting)
            .When(x => x.Protocol == ModelProviderProtocol.OpenAIChatCompletion)
            .WithMessage("协议专属设置与所选协议不一致。");
        RuleFor(x => x.Setting).Must(x => x is AnthropicModelProviderSetting)
            .When(x => x.Protocol == ModelProviderProtocol.Anthropic)
            .WithMessage("协议专属设置与所选协议不一致。");
        RuleFor(x => x.Setting).Must(x => x is OpenAIResponseModelProviderSetting)
            .When(x => x.Protocol == ModelProviderProtocol.OpenAIResponse)
            .WithMessage("协议专属设置与所选协议不一致。");
    }

    private static bool IsHttpUrl(string value)
    {
        return Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https";
    }
}
