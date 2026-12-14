using ErrorOr;
using Kuroe.Host.Ability.Tool.FileAccess.Contract.FilePaths;

namespace Kuroe.Host.Ability.Tool.FileAccess.Contract;

/// <summary>已解析的目录：列目录与遍历由目录自己控制。</summary>
public interface IResolvedDirectory : IResolvedEntry
{
    /// <summary>列出直接子项，按名字序数排序。</summary>
    ErrorOr<IReadOnlyList<DirectoryEntry>> Entries();

    /// <summary>按深度、类型与名称筛选遍历目录。</summary>
    /// <param name="depth">最大层级，1 只列直接子项，null 不限。</param>
    /// <param name="kind">条目类型过滤。</param>
    /// <param name="filter">名称筛选。</param>
    /// <param name="access">路径准入规则，null 表示沿用作用域规则。</param>
    ErrorOr<IReadOnlyList<DirectoryTreeEntry>> Walk(
        int? depth,
        DirectoryKind kind,
        FileFilter filter,
        ToolFilePathAccess? access = null);
}
