using ErrorOr;
using Kuroe.Host.Ability.Tool.Contract.Shared.Errors;
using Kuroe.Host.Ability.Tool.Contract.Shared.Paths;
using Kuroe.Host.Ability.Tool.FileAccess.Shared;

namespace Kuroe.Host.Ability.Tool.FileAccess;

/// <summary>把文件选择展开成文件集合：目录递归收集，显式文件直接加入，按完整路径去重并按序数排序。
/// 路径解析与边界沿用文件作用域，递归时跳过路径准入规则命中的条目、名称排除命中的目录与重解析点目录。</summary>
/// <param name="scope">候选文件的访问作用域。</param>
/// <param name="access">路径准入规则，null 表示不限制。</param>
public sealed class FileCandidates(FileScope scope, ToolPathAccess? access = null)
{
    private static readonly StringComparer PathComparer = OperatingSystem.IsWindows()
        ? StringComparer.OrdinalIgnoreCase
        : StringComparer.Ordinal;

    private readonly FileScope _scope = scope;
    private readonly ToolPathAccess? _access = access;

    /// <summary>展开路径范围并按完整路径去重，结果按序数排序。空集合表示路径基准目录。</summary>
    /// <param name="selection">路径范围与名称筛选。</param>
    public ErrorOr<IReadOnlyList<string>> Expand(FileSelection selection)
    {
        IReadOnlyList<string> scopes = selection.Paths.Count == 0 ? [string.Empty] : selection.Paths;
        HashSet<string> files = new(PathComparer);

        foreach (string path in scopes)
        {
            ErrorOr<string> resolved = _scope.Resolve(path);
            if (resolved.IsError)
            {
                return resolved.ErrorsOrEmptyList;
            }

            if (_access is not null)
            {
                ErrorOr<Success> allowed = _access.Check(path, resolved.Value, _scope.Root);
                if (allowed.IsError)
                {
                    return allowed.ErrorsOrEmptyList;
                }
            }

            if (_scope.Workspace.FileExists(resolved.Value))
            {
                if (IsIncludedFile(resolved.Value, selection.Filter))
                {
                    files.Add(resolved.Value);
                }

                continue;
            }

            if (!_scope.Workspace.DirectoryExists(resolved.Value))
            {
                return ToolErrors.Path($"{_scope.Display(path)} 不存在。");
            }

            Collect(resolved.Value, selection.Filter, files);
        }

        return files.OrderBy(file => file, StringComparer.Ordinal).ToArray();
    }

    /// <summary>递归收集目录内的文件，跳过路径准入规则命中的目录、名称排除命中的目录与重解析点目录。</summary>
    private void Collect(string directory, FileFilter filter, HashSet<string> files)
    {
        Queue<string> pending = new();
        pending.Enqueue(directory);

        while (pending.Count > 0)
        {
            string current = pending.Dequeue();
            if (IsExcludedDirectory(current, filter) || IsExcludedByAccess(current) || _scope.Workspace.IsReparsePoint(current))
            {
                continue;
            }

            try
            {
                foreach (string file in _scope.Workspace.Files(current)
                    .Where(file => filter.Matches(Path.GetFileName(file)) && !IsExcludedByAccess(file)))
                {
                    files.Add(file);
                }

                foreach (string child in _scope.Workspace.Directories(current))
                {
                    pending.Enqueue(child);
                }
            }
            catch (IOException)
            {
                // 目录读取失败时跳过
            }
            catch (UnauthorizedAccessException)
            {
                // 目录不可访问时跳过
            }
        }
    }

    /// <summary>显式文件是否被名称筛选接受，且没有落在被排除的目录内。</summary>
    private bool IsIncludedFile(string file, FileFilter filter)
    {
        if (!filter.Matches(Path.GetFileName(file)))
        {
            return false;
        }

        string relative = Path.GetRelativePath(_scope.Root, file);

        return !relative
            .Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries)
            .Any(filter.IsExcluded);
    }

    /// <summary>该目录是否被名称排除规则命中。</summary>
    private static bool IsExcludedDirectory(string directory, FileFilter filter) =>
        filter.IsExcluded(Path.GetFileName(directory));

    /// <summary>该条目是否被路径准入规则排除。</summary>
    private bool IsExcludedByAccess(string path) =>
        _access is not null && !_access.Allows(path, _scope.Root);
}
