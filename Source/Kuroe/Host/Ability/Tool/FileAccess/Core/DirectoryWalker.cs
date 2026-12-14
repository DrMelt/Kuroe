using ErrorOr;
using Kuroe.Host.Ability.Tool.FileAccess.Contract;
using Kuroe.Host.Ability.Tool.FileAccess.Contract.FilePaths;
using Kuroe.Host.Platform;

namespace Kuroe.Host.Ability.Tool.FileAccess;

/// <summary>目录遍历门面：把遍历委托给已解析目录条目。</summary>
/// <param name="scope">路径解析使用的作用域。</param>
/// <param name="access">路径准入规则，null 表示沿用作用域规则。</param>
public sealed class DirectoryWalker(IFileScope scope, ToolFilePathAccess? access = null)
{
    /// <summary>列举目录。深度为空表示不限，1 表示只列直接子项。</summary>
    /// <param name="path">相对路径基准目录的目录路径，空串表示基准目录。</param>
    /// <param name="depth">最大层级，1 只列直接子项，null 不限。</param>
    /// <param name="kind">条目类型过滤。</param>
    /// <param name="filter">名称筛选。</param>
    public ErrorOr<IReadOnlyList<DirectoryTreeEntry>> Walk(
        PathArgument path,
        int? depth,
        DirectoryKind kind,
        FileFilter filter)
    {
        ErrorOr<IResolvedDirectory> directory = scope.Directory(path);

        return directory.IsError
            ? directory.ErrorsOrEmptyList
            : directory.Value.Walk(depth, kind, filter, access);
    }
}
