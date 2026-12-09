using ErrorOr;
using Kuroe.Host.Ability.Tool.Contract.Shared.Arguments;
using Kuroe.Host.Ability.Tool.Contract.Shared.Errors;
using Kuroe.Host.Ability.Tool.Contract.Shared.Parameters;

namespace Kuroe.Host.Ability.Tool.Contract.Shared.Paths;

/// <summary>已绑定的路径参数：参数声明、文本取值能力与路径准入。调用期按路径范围解析实参并保持标量与列表形态。
/// 路径值不能为空白，也不能以冒号开头。</summary>
internal sealed class ToolPathParameter
{
    private readonly ToolParameter _parameter;
    private readonly IToolTextParameter _text;

    internal ToolPathParameter(
        ToolParameter parameter,
        IToolTextParameter text,
        ToolPathAccess? access)
    {
        _parameter = parameter;
        _text = text;
        Access = access;
    }

    /// <summary>参数名。</summary>
    public ToolName Name => _parameter.Name;

    /// <summary>参数是文本列表。</summary>
    public bool IsList => _text.IsList;

    /// <summary>路径准入，为空表示只执行路径范围边界。</summary>
    public ToolPathAccess? Access { get; }

    /// <summary>解析给出的路径值，未给出时交回空值。必填判断由调用校验统一完成。</summary>
    public ErrorOr<object?> Resolve(ToolArguments arguments, ToolPathScope paths)
    {
        IReadOnlyList<string> values = _text.Values(Name, arguments);
        if (values.Count == 0)
        {
            return (object?)null;
        }

        List<string> absolute = [];
        foreach (string value in values)
        {
            ErrorOr<string> path = ResolveValue(value, paths);
            if (path.IsError)
            {
                return path.ErrorsOrEmptyList;
            }

            absolute.Add(path.Value);
        }

        return IsList ? absolute : absolute[0];
    }

    /// <summary>校验并解析一个路径值：空白与 : 开头拒绝，其余按路径范围解析为绝对路径。</summary>
    private ErrorOr<string> ResolveValue(string value, ToolPathScope paths)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return ToolErrors.Argument($"路径参数 {Name.Value} 不能为空。");
        }

        if (value.StartsWith(':'))
        {
            return ToolErrors.Argument($"路径参数 {Name.Value} 不能以 : 开头。");
        }

        return paths.Resolve(value, Access);
    }
}