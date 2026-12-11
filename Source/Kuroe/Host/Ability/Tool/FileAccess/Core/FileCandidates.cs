using ErrorOr;
using Kuroe.Host.Ability.Tool.FileAccess.Shared;
using Kuroe.Host.Ability.Tool.FileAccess.Shared.FilePaths;
using Kuroe.Host.Platform;

namespace Kuroe.Host.Ability.Tool.FileAccess;

/// <summary>把文件选择展开成文件集合：目录递归收集，显式文件直接加入，按完整路径去重并按序数排序。</summary>
/// <param name="scope">文件选择的作用域。</param>
/// <param name="access">路径准入规则，null 表示沿用作用域规则。</param>
public sealed class FileCandidates(IFileScope scope, ToolFilePathAccess? access = null)
{
    private static readonly StringComparer PathComparer = OperatingSystem.IsWindows()
        ? StringComparer.OrdinalIgnoreCase
        : StringComparer.Ordinal;

    private readonly IFileScope _scope = scope;
    private readonly ToolFilePathAccess? _access = access;

    /// <summary>展开路径范围并按完整路径去重，结果按序数排序。空集合表示路径基准目录。</summary>
    /// <param name="selection">路径范围与名称筛选。</param>
    public ErrorOr<IReadOnlyList<ResolvedPath>> Expand(FileSelection selection)
    {
        IReadOnlyList<PathArgument> scopes = selection.Paths.Count == 0
            ? [PathArgument.Root]
            : selection.Paths;
        HashSet<string> files = new(PathComparer);

        foreach (PathArgument path in scopes)
        {
            ErrorOr<IResolvedEntry> entry = _scope.Entry(path);
            if (entry.IsError)
            {
                return entry.ErrorsOrEmptyList;
            }

            if (entry.Value is IResolvedFile)
            {
                if (IsIncludedFile(entry.Value.Path, selection.Filter))
                {
                    files.Add(entry.Value.Path.Value);
                }

                continue;
            }

            ErrorOr<IReadOnlyList<DirectoryTreeEntry>> walked =
                ((IResolvedDirectory)entry.Value).Walk(null, DirectoryKind.File, selection.Filter, _access);
            if (walked.IsError)
            {
                return walked.ErrorsOrEmptyList;
            }

            foreach (DirectoryTreeEntry item in walked.Value)
            {
                files.Add(Path.Combine(entry.Value.Path.Value, item.RelativePath));
            }
        }

        return files
            .OrderBy(file => file, StringComparer.Ordinal)
            .Select(ResolvedPath.FromAbsolute)
            .ToArray();
    }

    /// <summary>显式文件是否被名称筛选接受，且没有落在被排除的目录内。</summary>
    private bool IsIncludedFile(ResolvedPath file, FileFilter filter)
    {
        if (!filter.Matches(Path.GetFileName(file.Value)))
        {
            return false;
        }

        string relative = Path.GetRelativePath(_scope.Root.Value, file.Value);

        return !relative
            .Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries)
            .Any(filter.IsExcluded);
    }
}
