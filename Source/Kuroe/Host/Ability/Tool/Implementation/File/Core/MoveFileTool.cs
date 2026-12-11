
using ErrorOr;
using Files.Shared;
using Kuroe.Host.Ability.Tool.Contract;
using Kuroe.Host.Ability.Tool.Contract.Shared.Errors;
using Kuroe.Host.Ability.Tool.Contract.Shared.Paths;
using Kuroe.Host.Ability.Tool.Contract.Shared.Results;
using Kuroe.Host.Ability.Tool.Contract.Shared.Tools;
using Kuroe.Host.Ability.Tool.FileAccess.Shared;
using Kuroe.Host.Platform;

namespace Kuroe.Host.Ability.Tool.Implementation.File;

/// <summary>移动路径基准目录内文件或目录的工具。路径解析后必须落回工作路径内，目标已存在时拒绝。</summary>
public sealed class MoveFileTool : ITool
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

    /// <summary>本载体的函数声明。</summary>
    public IReadOnlyList<ToolFunction> Functions { get; }

    /// <summary>用工作目录与文件访问实现建立载体。</summary>
    public MoveFileTool(string workspaceRoot, IWorkspaceFiles files)
        : this(FileTools.Scope(workspaceRoot, files))
    {
    }

    /// <summary>用执行绑定与文件访问实现建立载体，工作路径与路径变量按文件工具实现解析。</summary>
    public MoveFileTool(ToolBinding binding, string workspaceRoot, IWorkspaceFiles files)
        : this(FileTools.Scope(binding, workspaceRoot, files))
    {
    }

    /// <summary>用已建立的文件访问作用域建立载体。</summary>
    public MoveFileTool(IFileScope scope)
    {
        _scope = scope;
        Functions = [Definition.BindData(FileToolJson.Default.MoveFileInput, Move)];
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

        ErrorOr<Success> moved = entry.Value.MoveTo(target);
        if (moved.IsError)
        {
            return moved.ErrorsOrEmptyList;
        }

        return ToolDataJson.Payload(
            new FileMoveData(input.Source, input.Target),
            FileToolJson.Default.FileMoveData);
    }
}
