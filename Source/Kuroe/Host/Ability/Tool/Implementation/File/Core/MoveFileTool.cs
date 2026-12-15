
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

/// <summary>移动路径基准目录内文件或目录的工具。路径解析后必须落回工作路径内，目标已存在时拒绝。</summary>
public sealed class MoveFileTool
{
    private const string SourceName = "source";
    private const string TargetName = "target";

    private readonly IFileScope _scope;

    /// <summary>把文件或目录移动到另一个路径。</summary>
    public static ToolDefinition Definition { get; } = ToolDefinition.WithData(
        new ToolPath("file/write/MoveFile"),
        "把路径基准目录内的文件或目录移动到另一个路径，移动到同一目录下的新名字即重命名。目标已存在时拒绝，目标父目录缺失时自动创建。",
        ToolInputSchema.FromType(FileToolJson.Default.MoveFileInput),
        FileToolJson.Default.FileMoveData,
        variables: [PathVariables.RootName]);

    /// <summary>本工具的函数。</summary>
    public ToolFunction Function { get; }

    /// <summary>用工作目录与文件访问实现建立工具。</summary>
    public MoveFileTool(string workspaceRoot, IWorkspaceFiles files)
        : this(FileTools.Scope(workspaceRoot, files))
    {
    }

    /// <summary>用执行绑定与文件访问实现建立工具，工作路径与路径变量按文件工具实现解析。</summary>
    public MoveFileTool(ToolBinding binding, string workspaceRoot, IWorkspaceFiles files)
        : this(FileTools.Scope(binding, workspaceRoot, files))
    {
    }

    /// <summary>用已建立的文件访问作用域建立工具。</summary>
    public MoveFileTool(IFileScope scope)
    {
        _scope = scope;
        Function = ToolFunction.Bind(Definition, FileToolJson.Default.MoveFileInput, Move);
    }

    /// <summary>把文件或目录移动到工作目录内的另一个路径，目标已存在时拒绝，父目录缺失时自动创建；错误与拒绝以 ErrorOr 表达。</summary>
    private ErrorOr<ToolPayload> Move(MoveFileInput input)
    {
        if (string.IsNullOrEmpty(input.Source))
        {
            return ToolErrors.Argument("缺少参数 source。");
        }

        ErrorOr<PathArgument> createdSource = PathArgument.Create(input.Source, SourceName);
        if (createdSource.IsError)
        {
            return ToolErrors.Argument(createdSource.FirstError.Description);
        }

        PathArgument source = createdSource.Value;

        if (string.IsNullOrEmpty(input.Target))
        {
            return ToolErrors.Argument("缺少参数 target。");
        }

        ErrorOr<PathArgument> createdTarget = PathArgument.Create(input.Target, TargetName);
        if (createdTarget.IsError)
        {
            return ToolErrors.Argument(createdTarget.FirstError.Description);
        }

        PathArgument target = createdTarget.Value;

        ErrorOr<IResolvedEntry> entry = _scope.Entry(source);
        if (entry.IsError)
        {
            return entry.ErrorsOrEmptyList;
        }

        ErrorOr<ResolvedPath> moved = entry.Value.MoveTo(target);
        if (moved.IsError)
        {
            return moved.ErrorsOrEmptyList;
        }

        return ToolDataJson.Payload(
            new FileMoveData(
                _scope.Root.Value,
                _scope.RelativePath(entry.Value.Path),
                _scope.RelativePath(moved.Value)),
            FileToolJson.Default.FileMoveData);
    }
}
