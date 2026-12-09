using ErrorOr;
using Kuroe.Host.Ability.Tool.Contract.Shared.Arguments;
using Kuroe.Host.Ability.Tool.Contract.Shared.Errors;

namespace Kuroe.Host.Ability.Tool.Contract.Shared.Parameters;

/// <summary>参数在调用期的公共规则：必填参数必须给出值。单个参数的形态合法性由参数类型保证。</summary>
public static class ToolParameterValidation
{
    /// <summary>必填参数缺省时的第一条拒绝错误，完整给出时为空。布尔参数不能必填，不参与这项检查。</summary>
    public static Error? MissingRequired(
        IReadOnlyList<ToolParameter> parameters,
        ToolArguments arguments) =>
        parameters
            .Where(parameter => parameter.Required && !parameter.HasValue(arguments))
            .Select(parameter => (Error?)ToolErrors.Argument($"缺少参数 {parameter.Name.Value}。"))
            .FirstOrDefault();
}