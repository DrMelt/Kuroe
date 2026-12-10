using System.Text;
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

/// <summary>把文本覆盖或追加写入路径基准目录内文件的工具。路径解析后必须落回工作路径内，父目录缺失时自动创建。</summary>
public sealed class WriteFileTool : ITool
{
    private const string PathName = "path";
    private const string EncodingName = "encoding";

    private readonly IFileScope _scope;
    private readonly IWorkspaceFiles _files;

    /// <summary>覆盖或追加写入文件。</summary>
    public static ToolDefinition Definition { get; } = ToolDefinition.WithData(
        new ToolPath("file/write/WriteFile"),
        "把文本写入路径基准目录内的文件，文件不存在时创建，已存在时覆盖；append 为真时追加到文件末尾。父目录缺失时自动创建。",
        ToolInputSchema.FromType(FileToolJson.Default.WriteFileInput),
        FileToolJson.Default.FileWriteData,
        variables: [PathVariables.RootName],
        workingPath: "{root}");

    /// <summary>本载体的函数声明。</summary>
    public IReadOnlyList<ToolFunction> Functions { get; }

    /// <summary>用工作目录与文件访问实现建立载体。</summary>
    public WriteFileTool(string baseDirectory, IWorkspaceFiles files)
        : this(ToolBinding.Root(baseDirectory), Definition, files)
    {
    }

    /// <summary>用执行绑定、工具定义与文件访问实现建立载体，工作路径与路径变量按定义解析。</summary>
    public WriteFileTool(ToolBinding binding, ToolDefinition definition, IWorkspaceFiles files)
        : this(FileTools.Scope(binding, definition, files), files)
    {
    }

    /// <summary>用已建立的文件访问作用域与文件访问实现建立载体。</summary>
    public WriteFileTool(IFileScope scope, IWorkspaceFiles files)
    {
        _scope = scope;
        _files = files;
        Functions = [Definition.BindData(FileToolJson.Default.WriteFileInput, Write)];
    }

    /// <summary>把文本覆盖或追加写入工作目录内的文件，父目录缺失时自动创建；错误与拒绝以 ErrorOr 表达。编码按 encoding 参数，缺省 UTF-8 无 BOM。</summary>
    private ErrorOr<ToolPayload> Write(WriteFileInput input)
    {
        if (string.IsNullOrEmpty(input.Path))
        {
            return ToolErrors.Argument("缺少参数 path。");
        }

        if (FileToolArguments.ValidatePath(PathName, input.Path) is { } invalidPath)
        {
            return invalidPath;
        }

        ErrorOr<Encoding> encoding = FileTools.ParseEncoding(input.Encoding, EncodingName);
        if (encoding.IsError)
        {
            return encoding.ErrorsOrEmptyList;
        }

        ErrorOr<string> resolved = _scope.Resolve(input.Path);
        if (resolved.IsError)
        {
            return resolved.ErrorsOrEmptyList;
        }

        if (_files.DirectoryExists(resolved.Value))
        {
            return ToolErrors.Path($"{input.Path} 是目录，不能写入。");
        }

        bool append = input.Append;
        try
        {
            string? directory = Path.GetDirectoryName(resolved.Value);
            if (!string.IsNullOrEmpty(directory))
            {
                _files.CreateDirectory(directory);
            }

            if (append)
            {
                _files.AppendText(resolved.Value, input.Content, encoding.Value);
            }
            else
            {
                _files.WriteText(resolved.Value, input.Content, encoding.Value);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return ToolErrors.WriteFailed($"写入 {input.Path} 失败：{ex.Message}");
        }

        return ToolDataJson.Payload(
            new FileWriteData(input.Path, input.Content.Length, append),
            FileToolJson.Default.FileWriteData);
    }
}
