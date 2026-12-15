
using ErrorOr;
using FileSystem.Contract;
using Kuroe.Host.Ability.Tool.Surface;
using Kuroe.Host.Ability.Tool.Surface.Contract.ErrorModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.Result;
using Kuroe.Host.Ability.Tool.Surface.Contract.Tool;
using Kuroe.Host.Ability.Tool.FileAccess.Contract;
using Kuroe.Host.Platform;

namespace Kuroe.Host.Ability.Tool.Implementation.File;

/// <summary>删除路径基准目录内文件或目录的工具。路径解析后必须落回工作路径内，非空目录需要 recursive，路径基准目录本身拒绝删除。</summary>
public sealed class DeleteFileTool
{
    private const string PathName = "path";

    private readonly IFileScope _scope;

    /// <summary>删除文件或目录。</summary>
    public static ToolDefinition Definition { get; } = ToolDefinition.WithData(
        new ToolPath("file/write/DeleteFile"),
        "删除路径基准目录内的文件或目录。文件直接删除；目录缺省只删除空目录。路径基准目录本身不能删除，目标不存在时拒绝。",
        ToolInputSchema.FromType(FileToolJson.Default.DeleteFileInput),
        FileToolJson.Default.FileDeleteData,
        variables: [PathVariables.RootName]);

    /// <summary>本工具的函数。</summary>
    public ToolFunction Function { get; }

    /// <summary>用工作目录与文件访问实现建立工具。</summary>
    public DeleteFileTool(string workspaceRoot, IWorkspaceFiles files)
        : this(FileTools.Scope(workspaceRoot, files))
    {
    }

    /// <summary>用执行绑定与文件访问实现建立工具，工作路径与路径变量按文件工具实现解析。</summary>
    public DeleteFileTool(ToolBinding binding, string workspaceRoot, IWorkspaceFiles files)
        : this(FileTools.Scope(binding, workspaceRoot, files))
    {
    }

    /// <summary>用已建立的文件访问作用域建立工具。</summary>
    public DeleteFileTool(IFileScope scope)
    {
        _scope = scope;
        Function = ToolFunction.Bind(Definition, FileToolJson.Default.DeleteFileInput, Delete);
    }

    /// <summary>删除工作目录内的文件或目录；错误与拒绝以 ErrorOr 表达。</summary>
    private ErrorOr<ToolPayload> Delete(DeleteFileInput input)
    {
        if (string.IsNullOrEmpty(input.Path))
        {
            return ToolErrors.Argument("缺少参数 path。");
        }

        ErrorOr<PathArgument> created = PathArgument.Create(input.Path, PathName);
        if (created.IsError)
        {
            return ToolErrors.Argument(created.FirstError.Description);
        }

        PathArgument path = created.Value;

        ErrorOr<IResolvedEntry> entry = _scope.Entry(path);
        if (entry.IsError)
        {
            return entry.ErrorsOrEmptyList;
        }

        ErrorOr<Success> deleted = entry.Value.Delete(input.Recursive);
        if (deleted.IsError)
        {
            return deleted.ErrorsOrEmptyList;
        }

        return ToolDataJson.Payload(
            new FileDeleteData(
                _scope.Root.Value,
                _scope.RelativePath(entry.Value.Path),
                entry.Value.IsDirectory ? FileEntryKind.Directory : FileEntryKind.File),
            FileToolJson.Default.FileDeleteData);
    }
}
