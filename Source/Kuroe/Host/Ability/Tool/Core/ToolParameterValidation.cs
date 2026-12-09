using ErrorOr;

namespace Kuroe.Host.Ability.Tool;

/// <summary>参数声明的合法性：类型组合、默认值、路径准入与 schema 的互斥规则。定义装配与命令配置共用这些规则。</summary>
public static class ToolParameterValidation
{
    /// <summary>一组参数的非法原因，按参数声明顺序给出。</summary>
    public static IReadOnlyList<string> Reasons(IReadOnlyList<ToolParameter> parameters) =>
        [.. parameters.SelectMany(Reasons)];

    /// <summary>一个参数的非法原因，按固定顺序给出。</summary>
    public static IReadOnlyList<string> Reasons(ToolParameter parameter)
    {
        List<string> reasons = [];
        string name = parameter.Name.Value;

        if (parameter.Flag && parameter.List)
        {
            reasons.Add($"参数 {name} 不能同时是布尔与列表。");
        }

        if (parameter.Flag && parameter.Path)
        {
            reasons.Add($"参数 {name} 不能同时是布尔与路径。");
        }

        if (parameter.Flag && parameter.Required)
        {
            reasons.Add($"参数 {name} 是布尔开关，不能是必填参数。");
        }

        if (parameter.Flag && parameter.AllowLeadingDash)
        {
            reasons.Add($"参数 {name} 是布尔开关，不取文本值，不能允许 - 开头的实参。");
        }

        if (parameter.Flag && parameter.DefaultFlag is null)
        {
            reasons.Add($"布尔参数 {name} 必须给出默认值。");
        }

        if (!parameter.Flag && parameter.DefaultFlag is not null)
        {
            reasons.Add($"参数 {name} 不是布尔参数，不能配置默认值。");
        }

        if (parameter.Required && parameter.DefaultFlag is not null)
        {
            reasons.Add($"必填参数 {name} 不能配置默认值。");
        }

        if (parameter.Path && parameter.AllowLeadingDash)
        {
            reasons.Add($"路径参数 {name} 不能允许以 - 开头的实参。");
        }

        if (parameter.PathAccess is not null && !parameter.Path)
        {
            reasons.Add($"参数 {name} 不是路径参数，不能配置路径准入规则。");
        }

        if (parameter.Schema is not null && (parameter.Flag || parameter.List || parameter.Path))
        {
            reasons.Add($"参数 {name} 配置了 Schema，不能同时是布尔、列表或路径参数。");
        }

        return reasons;
    }

    /// <summary>必填参数缺省时的第一条拒绝错误，完整给出时为空。布尔参数不能必填，不参与这项检查。</summary>
    public static Error? MissingRequired(
        IReadOnlyList<ToolParameter> parameters,
        ToolArguments arguments) =>
        parameters
            .Where(parameter => parameter.Required && !parameter.IsGiven(arguments))
            .Select(parameter => (Error?)ToolErrors.Argument($"缺少参数 {parameter.Name.Value}。"))
            .FirstOrDefault();
}