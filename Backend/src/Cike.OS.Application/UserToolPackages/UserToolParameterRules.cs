namespace Cike.OS.Application.UserToolPackages;

/// <summary>
/// 「必填参数是否有值」的判定。安装时缺必填参数的工具默认不启用（spec 0002）；
/// 启用本身是纯开关，后端不拿它拦请求，缺值只在打开开关时由前端弹窗引导补填。
/// </summary>
public static class UserToolParameterRules
{
    public static bool HasMissingRequired(IEnumerable<ToolParameterDefinition> parameters, IDictionary<string, string>? values)
    {
        foreach (var parameter in parameters)
        {
            if (!parameter.Required)
            {
                continue;
            }

            if (values is null || !values.TryGetValue(parameter.Code, out var value) || string.IsNullOrEmpty(value))
            {
                return true;
            }
        }

        return false;
    }
}
