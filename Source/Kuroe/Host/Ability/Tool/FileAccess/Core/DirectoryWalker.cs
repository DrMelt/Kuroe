using ErrorOr;
using Files.Shared;
using Kuroe.Host.Ability.Tool.Contract.Shared.Errors;
using Kuroe.Host.Ability.Tool.Contract.Shared.Paths;
using Kuroe.Host.Ability.Tool.FileAccess.Shared;

namespace Kuroe.Host.Ability.Tool.FileAccess;

/// <summary>目录遍历：按深度收集文件与目录，名称排除命中的目录不再进入，路径准入拒绝的条目跳过，重解析点目录跳过。</summary>
/// <param name="scope">路径解析与展示使用的作用域。</param>
/// <param name="files">文件访问实现。</param>
/// <param name="access">路径准入规则，null 表示不限制。</param>
public sealed class DirectoryWalker(IFileScope scope, IWorkspaceFiles files, ToolPathAccess? access = null)
{
    private readonly IFileScope _scope = scope;
    private readonly IWorkspaceFiles _files = files;
    private readonly ToolPathAccess? _access = access;

    /// <summary>列举目录。深度为空表示不限，1 表示只列直接子项。</summary>
    /// <param name="path">相对路径基准目录的目录路径，空串表示基准目录。</param>
    /// <param name="depth">最大层级，1 只列直接子项，null 不限。</param>
    /// <param name="kind">条目类型过滤。</param>
    /// <param name="filter">名称筛选。</param>
    public ErrorOr<IReadOnlyList<DirectoryTreeEntry>> Walk(
        string path,
        int? depth,
        DirectoryKind kind,
        FileFilter filter)
    {
        ErrorOr<string> resolved = _scope.Resolve(path);
        if (resolved.IsError)
        {
            return resolved.ErrorsOrEmptyList;
        }

        if (_files.FileExists(resolved.Value))
        {
            return ToolErrors.Path($"{_scope.Display(path)} 是文件，用 ReadFile 读取它的内容。");
        }

        if (!_files.DirectoryExists(resolved.Value))
        {
            return ToolErrors.Path($"{_scope.Display(path)} 不存在。");
        }

        List<DirectoryTreeEntry> entries = [];
        Queue<(string Directory, int Level)> pending = new();
        pending.Enqueue((resolved.Value, 0));

        while (pending.Count > 0)
        {
            (string current, int level) = pending.Dequeue();
            try
            {
                foreach (string file in _files.Files(current))
                {
                    string name = Path.GetFileName(file);
                    if (IsDeniedByAccess(file))
                    {
                        continue;
                    }

                    if (kind != DirectoryKind.Directory && filter.Matches(name))
                    {
                        entries.Add(new DirectoryTreeEntry(RelativePath(resolved.Value, file), false));
                    }
                }

                foreach (string directory in _files.Directories(current))
                {
                    string name = Path.GetFileName(directory);
                    if (filter.IsExcluded(name) || IsDeniedByAccess(directory) || _files.IsReparsePoint(directory))
                    {
                        continue;
                    }

                    if (kind != DirectoryKind.File && filter.IsIncluded(name))
                    {
                        entries.Add(new DirectoryTreeEntry(RelativePath(resolved.Value, directory), true));
                    }

                    if (depth is null || level < depth - 1)
                    {
                        pending.Enqueue((directory, level + 1));
                    }
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                if (current == resolved.Value)
                {
                    return ToolErrors.ReadFailed($"列目录 {_scope.Display(path)} 失败：{ex.Message}");
                }
            }
        }

        return entries.OrderBy(entry => entry.RelativePath, StringComparer.Ordinal).ToArray();
    }

    /// <summary>条目是否被路径准入规则拒绝。</summary>
    private bool IsDeniedByAccess(string path) =>
        _access is not null && !_access.Allows(path, _scope.Root);

    /// <summary>条目相对列举基准的路径。</summary>
    private static string RelativePath(string root, string path) => Path.GetRelativePath(root, path);
}
