
using ErrorOr;
using Files.Shared;
using Kuroe.Host.Ability.Tool.Contract;
using Kuroe.Host.Ability.Tool.Contract.Shared.Arguments;
using Kuroe.Host.Ability.Tool.Contract.Shared.Errors;
using Kuroe.Host.Ability.Tool.Contract.Shared.Parameters;
using Kuroe.Host.Ability.Tool.Contract.Shared.Paths;
using Kuroe.Host.Ability.Tool.Contract.Shared.Results;
using Kuroe.Host.Ability.Tool.Contract.Shared.Tools;
using Kuroe.Host.Ability.Tool.Parameters.Shared;
using Kuroe.Host.Ability.Tool.FileAccess.Shared;
using Kuroe.Host.Platform;

namespace Kuroe.Host.Ability.Tool.Implementation.File;

/// <summary>删除路径基准目录内文件或目录的工具。路径解析后必须落回工作路径内，非空目录需要 recursive，路径基准目录本身拒绝删除。</summary>
public sealed class DeleteFileTool : ITool
{
    private const string PathName = "path";
    private const string RecursiveName = "recursive";

    private readonly IFileScope _scope;
    private readonly IWorkspaceFiles _files;

    /// <summary>删除文件或目录。</summary>
    public static ToolDefinition Definition { get; } = new(
        new ToolPath("file/write/DeleteFile"),
        "删除路径基准目录内的文件或目录。文件直接删除；目录缺省只删除空目录。路径基准目录本身不能删除，目标不存在时拒绝。",
        [
            ToolParameterFactory.Text(new ToolName(PathName), "相对路径基准目录的现有文件或目录路径", required: true),
            ToolParameterFactory.Flag(new ToolName(RecursiveName), "删除目录时是否连同其内容一起删除，布尔，缺省为假", defaultFlag: false),
        ], [PathVariables.RootName], WorkingPath: "{root}",
        PathPolicy: new([new ToolPathRule(new ToolName(PathName), FileTools.PathAccess)]))
    {
        ReturnSchema = FileToolSchemas.Delete,
    };

    /// <summary>本载体的函数声明。</summary>
    public IReadOnlyList<ToolFunction> Functions { get; }

    /// <summary>用工作目录与文件访问实现建立载体。</summary>
    public DeleteFileTool(string baseDirectory, IWorkspaceFiles files)
        : this(ToolBinding.Root(baseDirectory), Definition, files)
    {
    }

    /// <summary>用执行绑定、工具定义与文件访问实现建立载体，工作路径与路径变量按定义解析。</summary>
    public DeleteFileTool(ToolBinding binding, ToolDefinition definition, IWorkspaceFiles files)
        : this(FileTools.Scope(binding, definition, files), files)
    {
    }

    /// <summary>用已建立的文件访问作用域与文件访问实现建立载体。</summary>
    public DeleteFileTool(IFileScope scope, IWorkspaceFiles files)
    {
        _scope = scope;
        _files = files;
        Functions = [Definition.BindData(Delete, scope.Paths)];
    }

    /// <summary>删除工作目录内的文件或目录；错误与拒绝以 ErrorOr 表达。</summary>
    private ErrorOr<ToolPayload> Delete(ToolArguments arguments)
    {
        string path = arguments.RequiredText(new ToolName(PathName));
        bool recursive = arguments.Flag(new ToolName(RecursiveName)) == true;

        ErrorOr<string> resolved = _scope.Resolve(path);
        if (resolved.IsError)
        {
            return resolved.ErrorsOrEmptyList;
        }

        if (WorkspacePath.IsSame(resolved.Value, _scope.Root))
        {
            return ToolErrors.Path($"{path} 是路径基准目录本身，不能删除。");
        }

        bool isDirectory = _files.DirectoryExists(resolved.Value);
        if (!isDirectory && !_files.FileExists(resolved.Value))
        {
            return ToolErrors.Path($"{path} 不存在。");
        }

        try
        {
            if (!isDirectory)
            {
                _files.DeleteFile(resolved.Value);
            }
            else if (!recursive && _files.Entries(resolved.Value).Count > 0)
            {
                return ToolErrors.Path($"目录 {path} 不为空，{RecursiveName} 为真时连同内容一起删除。");
            }
            else
            {
                _files.DeleteDirectory(resolved.Value, recursive);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return ToolErrors.WriteFailed($"删除 {path} 失败：{ex.Message}");
        }

        return ToolDataJson.Payload(
            new FileDeleteData(path, isDirectory ? FileEntryKind.Directory : FileEntryKind.File),
            FileToolJson.Default.FileDeleteData);
    }
}
