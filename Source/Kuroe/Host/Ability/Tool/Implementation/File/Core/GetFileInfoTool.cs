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

/// <summary>取路径基准目录内文件的文件系统信息的工具。路径解析后必须落回工作路径内，只受理文件。</summary>
public sealed class GetFileInfoTool : ITool
{
    private const string PathName = "path";

    private readonly IFileScope _scope;
    private readonly IWorkspaceFiles _files;

    /// <summary>取一个文件的文件系统信息。</summary>
    public static ToolDefinition Definition { get; } = new(
        new ToolPath("file/read/GetFileInfo"),
        "取路径基准目录内一个文件的文件系统信息：字节大小、创建/修改/访问时间、只读隐藏系统归档属性。只报文件系统事实，不判断内容；目录用 ListDirectory 列出条目。",
        [ToolParameterFactory.Text(new ToolName(PathName), "相对路径基准目录的文件路径", required: true)],
        [PathVariables.RootName], WorkingPath: "{root}",
        PathPolicy: new([new ToolPathRule(new ToolName(PathName), FileTools.PathAccess)]))
    {
        ReturnSchema = FileToolSchemas.Info,
    };

    /// <summary>本载体的函数声明。</summary>
    public IReadOnlyList<ToolFunction> Functions { get; }

    /// <summary>用工作目录与文件访问实现建立载体。</summary>
    public GetFileInfoTool(string baseDirectory, IWorkspaceFiles files)
        : this(ToolBinding.Root(baseDirectory), Definition, files)
    {
    }

    /// <summary>用执行绑定、工具定义与文件访问实现建立载体，工作路径与路径变量按定义解析。</summary>
    public GetFileInfoTool(ToolBinding binding, ToolDefinition definition, IWorkspaceFiles files)
        : this(FileTools.Scope(binding, definition, files), files)
    {
    }

    /// <summary>用已建立的文件访问作用域与文件访问实现建立载体。</summary>
    public GetFileInfoTool(IFileScope scope, IWorkspaceFiles files)
    {
        _scope = scope;
        _files = files;
        Functions = [Definition.BindData(Info, scope.Paths)];
    }

    /// <summary>取一个文件的文件系统事实并渲染成文本，错误与拒绝以 ErrorOr 表达。目录不受理，提示改用 ListDirectory。</summary>
    private ErrorOr<ToolPayload> Info(ToolArguments arguments)
    {
        string path = arguments.RequiredText(new ToolName(PathName));

        ErrorOr<string> file = _scope.ResolveFile(path, "ListDirectory");
        if (file.IsError)
        {
            return file.ErrorsOrEmptyList;
        }

        try
        {
            FileFacts facts = _files.Inspect(file.Value);

            return ToolDataJson.Payload(
                new FileInfoData(
                    path,
                    facts.Size,
                    facts.Created.ToString("yyyy-MM-dd HH:mm:ss"),
                    facts.LastWrite.ToString("yyyy-MM-dd HH:mm:ss"),
                    facts.LastAccess.ToString("yyyy-MM-dd HH:mm:ss"),
                    new FileAttributesData(
                        facts.Attributes.HasFlag(FileAttributes.ReadOnly),
                        facts.Attributes.HasFlag(FileAttributes.Hidden),
                        facts.Attributes.HasFlag(FileAttributes.System),
                        facts.Attributes.HasFlag(FileAttributes.Archive))),
                FileToolJson.Default.FileInfoData);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return ToolErrors.ReadFailed($"读取 {path} 信息失败：{ex.Message}");
        }
    }
}
