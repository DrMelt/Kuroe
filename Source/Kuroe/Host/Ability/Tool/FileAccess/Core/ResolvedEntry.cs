using ErrorOr;
using FileSystem.Contract;
using Kuroe.Host.Ability.Tool.Surface.Contract.ErrorModel;
using Kuroe.Host.Ability.Tool.FileAccess.Contract;
using Kuroe.Host.Platform;

namespace Kuroe.Host.Ability.Tool.FileAccess;

/// <summary>已解析条目的公共控制：根目录拒绝、目标存在拒绝、目录自嵌套拒绝、父目录创建与异常转换。</summary>
internal abstract class ResolvedEntry(
    FileScope scope,
    IWorkspaceFiles files,
    ResolvedPath path,
    string display) : IResolvedEntry
{
    protected FileScope Scope { get; } = scope;

    protected IWorkspaceFiles Files { get; } = files;

    public ResolvedPath Path => path;

    public string Display => display;

    public abstract bool IsDirectory { get; }

    protected abstract void DeleteCore(bool recursive);

    protected abstract void MoveCore(ResolvedPath target);

    public ErrorOr<Success> Delete(bool recursive)
    {
        if (WorkspacePath.IsSame(Path.Value, Scope.Root.Value))
        {
            return ToolErrors.Path($"{Display} 是路径基准目录本身，不能删除。");
        }

        try
        {
            if (IsDirectory && !recursive && Files.Entries(Path.Value).Count > 0)
            {
                return ToolErrors.Path($"目录 {Display} 不为空，recursive 为真时连同内容一起删除。");
            }

            DeleteCore(recursive);

            return Result.Success;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return ToolErrors.WriteFailed($"删除 {Display} 失败：{ex.Message}");
        }
    }

    public ErrorOr<ResolvedPath> MoveTo(PathArgument target)
    {
        ErrorOr<ResolvedPath> resolved = Scope.Resolve(target);
        if (resolved.IsError)
        {
            return resolved.ErrorsOrEmptyList;
        }

        if (Files.FileExists(resolved.Value.Value) || Files.DirectoryExists(resolved.Value.Value))
        {
            return ToolErrors.Path($"{target.Value} 已存在，不能覆盖。");
        }

        if (IsDirectory && WorkspacePath.IsWithin(Path.Value, resolved.Value.Value))
        {
            return ToolErrors.Path($"{target.Value} 在 {Display} 之内，不能移动到自身子目录。");
        }

        try
        {
            string? directory = System.IO.Path.GetDirectoryName(resolved.Value.Value);
            if (!string.IsNullOrEmpty(directory))
            {
                Files.CreateDirectory(directory);
            }

            MoveCore(resolved.Value);

            return resolved.Value;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return ToolErrors.WriteFailed($"移动 {Display} 到 {target.Value} 失败：{ex.Message}");
        }
    }
}