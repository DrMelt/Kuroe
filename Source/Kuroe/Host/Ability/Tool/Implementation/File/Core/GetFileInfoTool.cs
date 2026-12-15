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

/// <summary>取路径基准目录内文件的文件系统信息的工具。路径解析后必须落回工作路径内，只受理文件。</summary>
public sealed class GetFileInfoTool
{
    private const string PathName = "path";

    private readonly IFileScope _scope;

    /// <summary>取一个文件的文件系统信息。</summary>
    public static ToolDefinition Definition { get; } = ToolDefinition.WithData(
        new ToolPath("file/read/GetFileInfo"),
        "取路径基准目录内一个文件的文件系统信息：字节大小、创建/修改/访问时间、只读隐藏系统归档属性。只报文件系统事实，不判断内容；目录用 ListDirectory 列出条目。",
        ToolInputSchema.FromType(FileToolJson.Default.GetFileInfoInput),
        FileToolJson.Default.FileInfoData,
        variables: [PathVariables.RootName]);

    /// <summary>本工具的函数。</summary>
    public ToolFunction Function { get; }

    /// <summary>用工作目录与文件访问实现建立工具。</summary>
    public GetFileInfoTool(string workspaceRoot, IWorkspaceFiles files)
        : this(FileTools.Scope(workspaceRoot, files))
    {
    }

    /// <summary>用执行绑定与文件访问实现建立工具，工作路径与路径变量按文件工具实现解析。</summary>
    public GetFileInfoTool(ToolBinding binding, string workspaceRoot, IWorkspaceFiles files)
        : this(FileTools.Scope(binding, workspaceRoot, files))
    {
    }

    /// <summary>用已建立的文件访问作用域建立工具。</summary>
    public GetFileInfoTool(IFileScope scope)
    {
        _scope = scope;
        Function = ToolFunction.Bind(Definition, FileToolJson.Default.GetFileInfoInput, Info);
    }

    /// <summary>取一个文件的文件系统事实并渲染成文本，错误与拒绝以 ErrorOr 表达。目录不受理，提示改用 ListDirectory。</summary>
    private ErrorOr<ToolPayload> Info(GetFileInfoInput input)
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

        ErrorOr<IResolvedFile> file = _scope.File(path);
        if (file.IsError)
        {
            return file.ErrorsOrEmptyList;
        }

        ErrorOr<FileMetadata> facts = file.Value.Info();
        if (facts.IsError)
        {
            return facts.ErrorsOrEmptyList;
        }

        return ToolDataJson.Payload(
            new FileInfoData(
                _scope.Root.Value,
                _scope.RelativePath(file.Value.Path),
                facts.Value.Size,
                facts.Value.Created.ToString("yyyy-MM-dd HH:mm:ss"),
                facts.Value.LastWrite.ToString("yyyy-MM-dd HH:mm:ss"),
                facts.Value.LastAccess.ToString("yyyy-MM-dd HH:mm:ss"),
                new FileAttributesData(
                    facts.Value.Attributes.HasFlag(FileAttributes.ReadOnly),
                    facts.Value.Attributes.HasFlag(FileAttributes.Hidden),
                    facts.Value.Attributes.HasFlag(FileAttributes.System),
                    facts.Value.Attributes.HasFlag(FileAttributes.Archive))),
            FileToolJson.Default.FileInfoData);
    }
}
