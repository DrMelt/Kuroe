using ErrorOr;
using Files.Shared;
using Kuroe.Host.Ability.Tool.Contract.Shared.Errors;
using Kuroe.Host.Ability.Tool.FileAccess.Shared;
using Kuroe.Host.Ability.Tool.FileAccess.Shared.FilePaths;
using Kuroe.Host.Platform;

namespace Kuroe.Host.Ability.Tool.FileAccess;

/// <summary>已解析目录的列目录与遍历。</summary>
internal sealed class ResolvedDirectory(
    FileScope scope,
    IWorkspaceFiles files,
    ResolvedPath path,
    string display) : ResolvedEntry(scope, files, path, display), IResolvedDirectory
{
    public override bool IsDirectory => true;

    protected override void DeleteCore(bool recursive) => Files.DeleteDirectory(Path.Value, recursive);

    protected override void MoveCore(ResolvedPath target) => Files.MoveDirectory(Path.Value, target.Value);

    public ErrorOr<IReadOnlyList<DirectoryEntry>> Entries()
    {
        try
        {
            return Files.Entries(Path.Value)
                .Select(entry => new DirectoryEntry(System.IO.Path.GetFileName(entry), Files.DirectoryExists(entry)))
                .OrderBy(entry => entry.Name, StringComparer.Ordinal)
                .ToArray();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return ToolErrors.ReadFailed($"列目录 {Display} 失败：{ex.Message}");
        }
    }

    public ErrorOr<IReadOnlyList<DirectoryTreeEntry>> Walk(
        int? depth,
        DirectoryKind kind,
        FileFilter filter,
        ToolFilePathAccess? access = null)
    {
        List<DirectoryTreeEntry> entries = [];
        Queue<(ResolvedPath Directory, int Level)> pending = new();
        pending.Enqueue((Path, 0));

        while (pending.Count > 0)
        {
            (ResolvedPath current, int level) = pending.Dequeue();
            try
            {
                foreach (string file in Files.Files(current.Value))
                {
                    ResolvedPath entry = ResolvedPath.FromAbsolute(file);
                    string name = System.IO.Path.GetFileName(file);
                    if (Scope.IsDeniedByAccess(entry, access))
                    {
                        continue;
                    }

                    if (kind != DirectoryKind.Directory && filter.Matches(name))
                    {
                        entries.Add(new DirectoryTreeEntry(RelativePath(entry), false));
                    }
                }

                foreach (string directory in Files.Directories(current.Value))
                {
                    ResolvedPath entry = ResolvedPath.FromAbsolute(directory);
                    string name = System.IO.Path.GetFileName(directory);
                    if (filter.IsExcluded(name)
                        || Scope.IsDeniedByAccess(entry, access)
                        || Files.IsReparsePoint(directory))
                    {
                        continue;
                    }

                    if (kind != DirectoryKind.File && filter.IsIncluded(name))
                    {
                        entries.Add(new DirectoryTreeEntry(RelativePath(entry), true));
                    }

                    if (depth is null || level < depth - 1)
                    {
                        pending.Enqueue((entry, level + 1));
                    }
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                if (current == Path)
                {
                    return ToolErrors.ReadFailed($"列目录 {Display} 失败：{ex.Message}");
                }
            }
        }

        return entries.OrderBy(entry => entry.RelativePath, StringComparer.Ordinal).ToArray();
    }

    private string RelativePath(ResolvedPath path) =>
        System.IO.Path.GetRelativePath(Path.Value, path.Value);
}
