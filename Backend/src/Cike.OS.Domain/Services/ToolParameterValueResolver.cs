using Cike.Core.DependencyInjection;
using Cike.OS.Domain.Shared.Enums;
using Cike.OS.Domain.Shared.ValueObjects;

namespace Cike.OS.Domain.Services;

public class ToolParameterValueResolver : ISingletonDependency
{
    /// <summary>按工具此刻的参数定义解析配置值：只保留有值的已声明 code；必填缺值抛业务异常（运行时不挂载该工具）。</summary>
    public IReadOnlyDictionary<string, string> ResolveValues(
        IEnumerable<ToolParameterDefinition> parameters,
        IReadOnlyDictionary<string, string> configured)
    {
        var result = new Dictionary<string, string>();
        var declarations = parameters as ToolParameterDefinition[] ?? parameters.ToArray();

        foreach (var parameter in declarations)
        {
            if (string.IsNullOrWhiteSpace(parameter.Code))
            {
                throw new UserFriendlyException("Tool parameter code cannot be empty.");
            }

            if (configured.TryGetValue(parameter.Code, out var value) &&
                !string.IsNullOrWhiteSpace(value))
            {
                result[parameter.Code] = value;
            }
            else if (parameter.Required)
            {
                throw new UserFriendlyException($"Tool parameter '{parameter.Code}' is required.");
            }
        }

        return result;
    }

    public IReadOnlyDictionary<string, string> ResolveValueSlots(
        IReadOnlyDictionary<string, ToolValue> valueSlots,
        IReadOnlyDictionary<string, string> configured,
        IEnumerable<ToolParameterDefinition> parameters)
    {
        var result = new Dictionary<string, string>();

        foreach (var (slotName, toolValue) in valueSlots)
        {
            result[slotName] = Resolve(toolValue, configured, parameters);
        }

        return result;
    }

    public string Resolve(
        ToolValue toolValue,
        IReadOnlyDictionary<string, string> configured,
        IEnumerable<ToolParameterDefinition> parameters)
    {
        if (toolValue.Type == ToolValueType.Literal)
        {
            return toolValue.Value;
        }

        if (toolValue.Type == ToolValueType.ParameterReference)
        {
            if (!parameters.Any(p => p.Code == toolValue.Value))
            {
                throw new UserFriendlyException($"Tool parameter '{toolValue.Value}' is not declared.");
            }

            if (!configured.TryGetValue(toolValue.Value, out var value) ||
                string.IsNullOrWhiteSpace(value))
            {
                throw new UserFriendlyException($"Tool parameter '{toolValue.Value}' has no value.");
            }

            return value;
        }

        throw new UserFriendlyException("A tool value must be either a literal or a parameter reference.");
    }
}
