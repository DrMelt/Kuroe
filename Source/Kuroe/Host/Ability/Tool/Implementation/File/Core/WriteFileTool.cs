using System.Text;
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

/// <summary>把文本覆盖或追加写入路径基准目录内文件的工具。路径解析后必须落回工作路径内，父目录缺失时自动创建。</summary>
public sealed class WriteFileTool : ITool
{
    private const string PathName = "path";
    private const string ContentName = "content";
    private const string EncodingName = "encoding";
    private const string AppendName = "append";

    private readonly IFileScope _scope;
    private readonly IWorkspaceFiles _files;

    /// <summary>覆盖或追加写入文件。</summary>
    public static ToolDefinition Definition { get; } = new(
        new ToolPath("file/write/WriteFile"),
        $"把文本写入路径基准目录内的文件，文件不存在时创建，已存在时覆盖；{AppendName} 为真时追加到文件末尾。父目录缺失时自动创建。",
        [
            ToolParameterFactory.Text(new ToolName(PathName), "相对路径基准目录的文件路径", required: true),
            ToolParameterFactory.Text(new ToolName(ContentName), "要写入文件的文本", required: true),
            ToolParameterFactory.Text(new ToolName(EncodingName), "写回编码，支持 utf-8、utf-8-bom、utf-16、utf-16be，缺省 utf-8 不带 BOM"),
            ToolParameterFactory.Flag(new ToolName(AppendName), "追加写入文件末尾，布尔，缺省为假表示覆盖", defaultFlag: false),
        ], [PathVariables.RootName], WorkingPath: "{root}",
        PathPolicy: new([new ToolPathRule(new ToolName(PathName), FileTools.PathAccess)]))
    {
        ReturnSchema = FileToolSchemas.Write,
    };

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
        Functions = [Definition.BindData(Write, scope.Paths)];
    }

    /// <summary>把文本覆盖或追加写入工作目录内的文件，父目录缺失时自动创建；错误与拒绝以 ErrorOr 表达。编码按 encoding 参数，缺省 UTF-8 无 BOM。</summary>
    private ErrorOr<ToolPayload> Write(ToolArguments arguments)
    {
        string path = arguments.RequiredText(new ToolName(PathName));

        string content = arguments.RequiredText(new ToolName(ContentName));

        ErrorOr<Encoding> encoding = FileTools.ParseEncoding(arguments.Text(new ToolName(EncodingName)), EncodingName);
        if (encoding.IsError)
        {
            return encoding.ErrorsOrEmptyList;
        }

        ErrorOr<string> resolved = _scope.Resolve(path);
        if (resolved.IsError)
        {
            return resolved.ErrorsOrEmptyList;
        }

        if (_files.DirectoryExists(resolved.Value))
        {
            return ToolErrors.Path($"{path} 是目录，不能写入。");
        }

        bool append = arguments.Flag(new ToolName(AppendName)) == true;
        try
        {
            string? directory = Path.GetDirectoryName(resolved.Value);
            if (!string.IsNullOrEmpty(directory))
            {
                _files.CreateDirectory(directory);
            }

            if (append)
            {
                _files.AppendText(resolved.Value, content, encoding.Value);
            }
            else
            {
                _files.WriteText(resolved.Value, content, encoding.Value);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return ToolErrors.WriteFailed($"写入 {path} 失败：{ex.Message}");
        }

        return ToolDataJson.Payload(
            new FileWriteData(path, content.Length, append),
            FileToolJson.Default.FileWriteData);
    }
}
