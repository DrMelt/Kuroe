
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
    private readonly IWorkspaceFiles _files;

    /// <summary>把文件或目录移动到另一个路径。</summary>
    public static ToolDefinition Definition { get; } = ToolDefinition.WithData(
        new ToolPath("file/write/MoveFile"),
        "把路径基准目录内的文件或目录移动到另一个路径，移动到同一目录下的新名字即重命名。目标已存在时拒绝，目标父目录缺失时自动创建。",
        ToolInputSchema.FromType(FileToolJson.Default.MoveFileInput),
        FileToolJson.Default.FileMoveData,
        variables: [PathVariables.RootName],
        workingPath: "{root}");

    /// <summary>本载体的函数声明。</summary>
    public IReadOnlyList<ToolFunction> Functions { get; }

    /// <summary>用工作目录与文件访问实现建立载体。</summary>
    public MoveFileTool(string baseDirectory, IWorkspaceFiles files)
        : this(ToolBinding.Root(baseDirectory), Definition, files)
    {
    }

    /// <summary>用执行绑定、工具定义与文件访问实现建立载体，工作路径与路径变量按定义解析。</summary>
    public MoveFileTool(ToolBinding binding, ToolDefinition definition, IWorkspaceFiles files)
        : this(FileTools.Scope(binding, definition, files), files)
    {
    }

    /// <summary>用已建立的文件访问作用域与文件访问实现建立载体。</summary>
    public MoveFileTool(IFileScope scope, IWorkspaceFiles files)
    {
        _scope = scope;
        _files = files;
        Functions = [Definition.BindData(FileToolJson.Default.MoveFileInput, Move)];
    }

    /// <summary>把文件或目录移动到工作目录内的另一个路径，目标已存在时拒绝，父目录缺失时自动创建；错误与拒绝以 ErrorOr 表达。</summary>
    private ErrorOr<ToolPayload> Move(MoveFileInput input)
    {
        if (string.IsNullOrEmpty(input.Source))
        {
            return ToolErrors.Argument("缺少参数 source。");
        }

        if (FileToolArguments.ValidatePath(SourceName, input.Source) is { } invalidSource)
        {
            return invalidSource;
        }

        if (string.IsNullOrEmpty(input.Target))
        {
            return ToolErrors.Argument("缺少参数 target。");
        }

        if (FileToolArguments.ValidatePath(TargetName, input.Target) is { } invalidTarget)
        {
            return invalidTarget;
        }

        ErrorOr<string> resolvedSource = _scope.Resolve(input.Source);
        if (resolvedSource.IsError)
        {
            return resolvedSource.ErrorsOrEmptyList;
        }

        ErrorOr<string> resolvedTarget = _scope.Resolve(input.Target);
        if (resolvedTarget.IsError)
        {
            return resolvedTarget.ErrorsOrEmptyList;
        }

        bool isDirectory = _files.DirectoryExists(resolvedSource.Value);
        if (!isDirectory && !_files.FileExists(resolvedSource.Value))
        {
            return ToolErrors.Path($"{input.Source} 不存在。");
        }

        if (_files.FileExists(resolvedTarget.Value) || _files.DirectoryExists(resolvedTarget.Value))
        {
            return ToolErrors.Path($"{input.Target} 已存在，不能覆盖。");
        }

        if (isDirectory && WorkspacePath.IsWithin(resolvedSource.Value, resolvedTarget.Value))
        {
            return ToolErrors.Path($"{input.Target} 在 {input.Source} 之内，不能移动到自身子目录。");
        }

        try
        {
            string? directory = Path.GetDirectoryName(resolvedTarget.Value);
            if (!string.IsNullOrEmpty(directory))
            {
                _files.CreateDirectory(directory);
            }

            if (isDirectory)
            {
                _files.MoveDirectory(resolvedSource.Value, resolvedTarget.Value);
            }
            else
            {
                _files.MoveFile(resolvedSource.Value, resolvedTarget.Value);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return ToolErrors.WriteFailed($"移动 {input.Source} 到 {input.Target} 失败：{ex.Message}");
        }

        return ToolDataJson.Payload(
            new FileMoveData(input.Source, input.Target),
            FileToolJson.Default.FileMoveData);
    }
}
