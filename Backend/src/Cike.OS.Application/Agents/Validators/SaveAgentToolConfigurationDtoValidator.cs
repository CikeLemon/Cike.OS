using Cike.OS.Application.Contracts.Agents.Dtos;
using FluentValidation;

namespace Cike.OS.Application.Agents.Validators;

/// <summary>提交的一条工具配置的校验：工具是否已绑定、是否声明了参数由 Handler 查库裁决；必填参数是否有值不在管理端校验（运行时按当前定义解析）。</summary>
public class SaveAgentToolConfigurationDtoValidator : AbstractValidator<SaveAgentToolConfigurationDto>
{
    public SaveAgentToolConfigurationDtoValidator()
    {
        RuleFor(x => x.ToolId)
            .GreaterThan(0).WithMessage("工具 Id 不合法。");

        // 值字典为 null 合法（等价于空）；key 不能为空，值允许空串
        RuleFor(x => x.Values)
            .Must(values => values == null || values.Keys.All(key => !string.IsNullOrWhiteSpace(key)))
            .WithMessage("参数 code 不能为空。");
    }
}
