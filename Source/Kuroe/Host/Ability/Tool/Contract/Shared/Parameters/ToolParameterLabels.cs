namespace Kuroe.Host.Ability.Tool.Contract.Shared.Parameters;

/// <summary>工具参数的展示名。</summary>
public static class ToolParameterLabels
{
    /// <summary>参数表的展示：列表参数加 []，必填参数加 *，参数之间用、分隔。</summary>
    public static string Labels(this IReadOnlyList<ToolParameter> parameters) =>
        string.Join("、", parameters.Select(Label));

    /// <summary>单个参数的展示名：列表参数加 []，必填参数加 *。</summary>
    public static string Label(ToolParameter parameter) =>
        parameter.Name.Value
        + (parameter.Shape is IToolTextParameter { IsList: true } ? "[]" : string.Empty)
        + (parameter.Required ? "*" : string.Empty);
}