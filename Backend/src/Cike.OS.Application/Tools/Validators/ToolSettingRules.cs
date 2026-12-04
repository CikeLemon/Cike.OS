using Cike.OS.Application.SkillPackages;

namespace Cike.OS.Application.Tools.Validators;

public static class ToolSettingRules
{
    public static void Apply<T>(AbstractValidator<T> validator, Expression<Func<T, ToolType>> type, Expression<Func<T, ToolSetting>> setting)
        where T : class
    {
        var typeOf = type.Compile();

        validator.RuleFor(setting).Must(x => x is SkillToolSetting)
            .When(x => typeOf(x) == ToolType.Skill)
            .WithMessage("工具设置与所选类型不一致。");
        validator.RuleFor(setting).Must(x => x is not SkillToolSetting s || SkillDirectoryRules.IsValid(s.Directory))
            .When(x => typeOf(x) == ToolType.Skill)
            .WithMessage("技能目录不合法，请先上传技能压缩包。");

        validator.RuleFor(setting).Must(x => x is HttpMcpToolSetting)
            .When(x => typeOf(x) == ToolType.HttpMcp)
            .WithMessage("工具设置与所选类型不一致。");
        validator.RuleFor(setting).Must(x => x is not HttpMcpToolSetting s || !string.IsNullOrWhiteSpace(s.Name))
            .When(x => typeOf(x) == ToolType.HttpMcp)
            .WithMessage("MCP 服务名不能为空。");
        validator.RuleFor(setting).Must(x => x is not HttpMcpToolSetting s || IsHttpUrl(s.Endpoint))
            .When(x => typeOf(x) == ToolType.HttpMcp)
            .WithMessage("MCP 服务地址必须是合法的 http / https 地址。");

        validator.RuleFor(setting).Must(x => x is StdioMcpToolSetting)
            .When(x => typeOf(x) == ToolType.StdioMcp)
            .WithMessage("工具设置与所选类型不一致。");
        validator.RuleFor(setting).Must(x => x is not StdioMcpToolSetting s || !string.IsNullOrWhiteSpace(s.Name))
            .When(x => typeOf(x) == ToolType.StdioMcp)
            .WithMessage("MCP 服务名不能为空。");
        validator.RuleFor(setting).Must(x => x is not StdioMcpToolSetting s || !string.IsNullOrWhiteSpace(s.Command))
            .When(x => typeOf(x) == ToolType.StdioMcp)
            .WithMessage("命令不能为空。");
    }

    private static bool IsHttpUrl(string? value)
    {
        return Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https";
    }
}
