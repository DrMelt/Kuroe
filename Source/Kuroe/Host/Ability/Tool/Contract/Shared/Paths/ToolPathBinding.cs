using ErrorOr;
using Kuroe.Host.Ability.Tool.Contract.Shared.Arguments;

namespace Kuroe.Host.Ability.Tool.Contract.Shared.Paths;

/// <summary>一次工具定义的路径参数绑定：保存已绑定的路径参数，调用期解析为根目录内的绝对路径并生成替换表。</summary>
public sealed class ToolPathBinding
{
    private readonly IReadOnlyList<ToolPathParameter> _parameters;

    internal ToolPathBinding(IReadOnlyList<ToolPathParameter> parameters)
    {
        _parameters = parameters;
    }

    /// <summary>没有路径参数。</summary>
    public static ToolPathBinding Empty { get; } = new([]);

    /// <summary>是否存在路径参数。</summary>
    public bool HasParameters => _parameters.Count > 0;

    /// <summary>解析全部路径参数，返回按参数名给出的替换值，未给出的参数不出现在结果里。任一参数不通过时交回第一条拒绝错误。</summary>
    public ErrorOr<IReadOnlyDictionary<ToolName, object?>> Resolve(
        ToolArguments arguments,
        ToolPathScope paths)
    {
        Dictionary<ToolName, object?> resolved = [];

        foreach (ToolPathParameter parameter in _parameters)
        {
            ErrorOr<object?> value = parameter.Resolve(arguments, paths);
            if (value.IsError)
            {
                return value.ErrorsOrEmptyList;
            }

            if (value.Value is { } present)
            {
                resolved[parameter.Name] = present;
            }
        }

        return resolved;
    }
}