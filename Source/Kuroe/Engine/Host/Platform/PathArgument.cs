using ErrorOr;

namespace Kuroe.Host.Platform;

/// <summary>模型给出的路径原文：未解析，未校验边界与准入。路径解析的输入只接受这一形态。</summary>
public readonly record struct PathArgument
{
    private readonly string? _value;

    private PathArgument(string? value) => _value = value;

    /// <summary>表示路径基准目录的路径参数。</summary>
    public static PathArgument Root { get; } = new(null);

    /// <summary>路径原文。</summary>
    public string Value => _value ?? string.Empty;

    /// <summary>由路径原文建立路径参数。空值与冒号前缀返回参数错误。</summary>
    /// <param name="value">路径原文。</param>
    /// <param name="name">参数名，错误说明里使用。</param>
    public static ErrorOr<PathArgument> Create(string? value, string name)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return Error.Validation(PathErrorCodes.Path, $"路径参数 {name} 不能为空。");
        }

        if (value.StartsWith(':'))
        {
            return Error.Validation(PathErrorCodes.Path, $"路径参数 {name} 不能以 : 开头。");
        }

        return new PathArgument(value);
    }

    /// <summary>由已解析路径建立路径参数。</summary>
    /// <param name="path">已解析的绝对路径。</param>
    public static PathArgument FromResolved(ResolvedPath path) =>
        path.Value.Length == 0 ? Root : new PathArgument(path.Value);

    /// <summary>路径原文的文本形式。</summary>
    public override string ToString() => Value;
}