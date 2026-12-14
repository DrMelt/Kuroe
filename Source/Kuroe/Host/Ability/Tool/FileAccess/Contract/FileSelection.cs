using ErrorOr;
using Kuroe.Host.Platform;

namespace Kuroe.Host.Ability.Tool.FileAccess.Contract;

/// <summary>一次文件选择：路径范围与名称筛选。路径由文件作用域解析与校验。</summary>
/// <param name="Paths">目录或文件范围，空集合表示路径基准目录。</param>
/// <param name="Filter">名称筛选。</param>
public sealed record FileSelection(IReadOnlyList<PathArgument> Paths, FileFilter Filter)
{
    /// <summary>从工具实参建立文件选择。名称模式非法时返回参数错误。</summary>
    /// <param name="paths">目录或文件范围，null 或空集合表示路径基准目录。</param>
    /// <param name="include">包含模式，null 或空集合表示不限制。</param>
    /// <param name="exclude">排除模式，null 或空集合表示不排除。</param>
    public static ErrorOr<FileSelection> Create(
        IReadOnlyList<string>? paths,
        IReadOnlyList<string>? include,
        IReadOnlyList<string>? exclude)
    {
        ErrorOr<FileFilter> filter = FileFilter.Create(include, exclude);
        if (filter.IsError)
        {
            return filter.ErrorsOrEmptyList;
        }

        List<PathArgument> arguments = [];
        foreach (string path in paths ?? [])
        {
            ErrorOr<PathArgument> argument = PathArgument.Create(path, "paths");
            if (argument.IsError)
            {
                return argument.ErrorsOrEmptyList;
            }

            arguments.Add(argument.Value);
        }

        return new FileSelection(arguments, filter.Value);
    }
}
