using ErrorOr;
using Kuroe.Host.Ability.Tool.Contract.Shared.Arguments;
using Kuroe.Host.Ability.Tool.Contract.Shared.Parameters;
using Kuroe.Host.Ability.Tool.Contract.Shared.Paths;

namespace Kuroe.Host.Ability.Tool.Contract.Shared.Tools;

/// <summary>一次调用的统一校验：互斥组、必填参数与路径解析。工具函数与命令工具共用同一顺序。</summary>
public static class ToolCallValidation
{
    /// <summary>校验互斥组与必填参数，再解析绑定后的路径参数，返回路径替换值。没有路径参数时替换值为空。</summary>
    public static ErrorOr<IReadOnlyDictionary<ToolName, object?>> Validate(
        ToolDefinition definition,
        ToolArguments arguments,
        ToolPathBinding paths,
        ToolPathScope? scope)
    {
        foreach (ToolParameterGroup group in definition.ParameterGroups)
        {
            ErrorOr<Success> checkedValue = group.Check(definition.Parameters, arguments);
            if (checkedValue.IsError)
            {
                return checkedValue.ErrorsOrEmptyList;
            }
        }

        if (ToolParameterValidation.MissingRequired(definition.Parameters, arguments) is { } missing)
        {
            return missing;
        }

        return scope is { } pathScope && paths.HasParameters
            ? paths.Resolve(arguments, pathScope)
            : new Dictionary<ToolName, object?>();
    }
}