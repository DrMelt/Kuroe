using System.Text;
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

/// <summary>把文本覆盖或追加写入路径基准目录内文件的工具。路径解析后必须落回工作路径内，父目录缺失时自动创建。</summary>
public sealed class WriteFileTool
{
    private const string PathName = "path";
    private const string EncodingName = "encoding";

    private readonly IFileScope _scope;

    /// <summary>覆盖或追加写入文件。</summary>
    public static ToolDefinition Definition { get; } = ToolDefinition.WithData(
        new ToolPath("file/write/WriteFile"),
        "把文本写入路径基准目录内的文件，文件不存在时创建，已存在时覆盖；append 为真时追加到文件末尾。父目录缺失时自动创建。",
        ToolInputSchema.FromType(FileToolJson.Default.WriteFileInput),
        FileToolJson.Default.FileWriteData,
        variables: [PathVariables.RootName]);

    /// <summary>本工具的函数。</summary>
    public ToolFunction Function { get; }

    /// <summary>用工作目录与文件访问实现建立工具。</summary>
    public WriteFileTool(string workspaceRoot, IWorkspaceFiles files)
        : this(FileTools.Scope(workspaceRoot, files))
    {
    }

    /// <summary>用执行绑定与文件访问实现建立工具，工作路径与路径变量按文件工具实现解析。</summary>
    public WriteFileTool(ToolBinding binding, string workspaceRoot, IWorkspaceFiles files)
        : this(FileTools.Scope(binding, workspaceRoot, files))
    {
    }

    /// <summary>用已建立的文件访问作用域建立工具。</summary>
    public WriteFileTool(IFileScope scope)
    {
        _scope = scope;
        Function = ToolFunction.Bind(Definition, FileToolJson.Default.WriteFileInput, Write);
    }

    /// <summary>把文本覆盖或追加写入工作目录内的文件，父目录缺失时自动创建；错误与拒绝以 ErrorOr 表达。编码按 encoding 参数，缺省 UTF-8 无 BOM。</summary>
    private ErrorOr<ToolPayload> Write(WriteFileInput input)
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

        ErrorOr<Encoding> encoding = FileTools.ParseEncoding(input.Encoding, EncodingName);
        if (encoding.IsError)
        {
            return encoding.ErrorsOrEmptyList;
        }

        ErrorOr<IResolvedFile> file = _scope.FileTarget(path);
        if (file.IsError)
        {
            return file.ErrorsOrEmptyList;
        }

        ErrorOr<Success> written = file.Value.Write(input.Content, encoding.Value, input.Append);
        if (written.IsError)
        {
            return written.ErrorsOrEmptyList;
        }

        return ToolDataJson.Payload(
            new FileWriteData(
                _scope.Root.Value,
                _scope.RelativePath(file.Value.Path),
                input.Content.Length,
                input.Append),
            FileToolJson.Default.FileWriteData);
    }
}
