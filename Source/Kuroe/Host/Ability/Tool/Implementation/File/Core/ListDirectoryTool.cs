using System.Globalization;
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

/// <summary>列出路径基准目录内目录条目的工具。路径解析后必须落回工作路径内。</summary>
public sealed class ListDirectoryTool
{
    private const string PathName = "path";
    private const string Recursive = "recursive";
    private const string Depth = "depth";
    private const string Kind = "kind";

    private readonly IFileScope _scope;

    /// <summary>列出目录条目。</summary>
    public static ToolDefinition Definition { get; } = ToolDefinition.WithData(
        new ToolPath("file/read/ListDirectory"),
        $"列出路径基准目录内一个目录的条目。缺省只列直接子项，{Recursive} 为真或给出 {Depth} 时递归。名称筛选只匹配文件名或目录名，* 匹配任意字符，? 匹配一个字符，区分大小写。包含模式只筛选输出条目，排除模式命中目录时整棵子树不再进入。条目最多返回 {DirectoryListingLimit.MaxEntries} 条，超出时截断并在 data 中给出总数与截断标记。",
        ToolInputSchema.FromType(FileToolJson.Default.ListDirectoryInput),
        FileToolJson.Default.FileListData,
        variables: [PathVariables.RootName]);

    /// <summary>本工具的函数。</summary>
    public ToolFunction Function { get; }

    /// <summary>用工作目录与文件访问实现建立工具。</summary>
    public ListDirectoryTool(string workspaceRoot, IWorkspaceFiles files)
        : this(FileTools.Scope(workspaceRoot, files))
    {
    }

    /// <summary>用执行绑定与文件访问实现建立工具，工作路径与路径变量按文件工具实现解析。</summary>
    public ListDirectoryTool(ToolBinding binding, string workspaceRoot, IWorkspaceFiles files)
        : this(FileTools.Scope(binding, workspaceRoot, files))
    {
    }

    /// <summary>用已建立的文件访问作用域建立工具。</summary>
    public ListDirectoryTool(IFileScope scope)
    {
        _scope = scope;
        Function = ToolFunction.Bind(Definition, FileToolJson.Default.ListDirectoryInput, List);
    }

    /// <summary>列出目录条目，按相对路径序数排序并标注目录；错误与拒绝以 ErrorOr 表达。</summary>
    private ErrorOr<ToolPayload> List(ListDirectoryInput input)
    {
        ErrorOr<PathArgument> created = string.IsNullOrEmpty(input.Path)
            ? PathArgument.Root
            : PathArgument.Create(input.Path, PathName);
        if (created.IsError)
        {
            return ToolErrors.Argument(created.FirstError.Description);
        }

        PathArgument path = created.Value;

        bool recursive = input.Recursive;
        bool depthGiven = input.Depth is not null;

        if (ToolArgumentRules.Exclusive((Recursive, recursive), (Depth, depthGiven)) is { } conflict)
        {
            return conflict;
        }

        ErrorOr<int?> depth = ParseDepth(input.Depth);
        if (depth.IsError)
        {
            return depth.ErrorsOrEmptyList;
        }

        ErrorOr<DirectoryKind> kind = ParseKind(input.Kind);
        if (kind.IsError)
        {
            return kind.ErrorsOrEmptyList;
        }

        ErrorOr<FileFilter> filter = FileFilter.Create(input.Include, input.Exclude);
        if (filter.IsError)
        {
            return filter.ErrorsOrEmptyList;
        }

        int? effectiveDepth = depth.Value ?? (recursive ? null : 1);

        ErrorOr<IResolvedDirectory> directory = _scope.Directory(path, "ReadFile");
        if (directory.IsError)
        {
            return directory.ErrorsOrEmptyList;
        }

        ErrorOr<IReadOnlyList<DirectoryTreeEntry>> entries =
            directory.Value.Walk(effectiveDepth, kind.Value, filter.Value);
        if (entries.IsError)
        {
            return entries.ErrorsOrEmptyList;
        }

        int totalEntries = entries.Value.Count;
        FileListData data = new(
            _scope.Root.Value,
            _scope.RelativePath(directory.Value.Path),
            [
                .. entries.Value
                    .Take(DirectoryListingLimit.MaxEntries)
                    .Select(entry => new FileEntryData(
                        _scope.RelativePath(ResolvedPath.FromAbsolute(
                            Path.Combine(directory.Value.Path.Value, entry.RelativePath))),
                        entry.IsDirectory ? FileEntryKind.Directory : FileEntryKind.File)),
            ],
            totalEntries,
            totalEntries > DirectoryListingLimit.MaxEntries);

        return ToolDataJson.Payload(data, FileToolJson.Default.FileListData);
    }

    /// <summary>解析最大层级。省略时为空，小于 1 与非数字拒绝。</summary>
    private static ErrorOr<int?> ParseDepth(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return (int?)null;
        }

        return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) && value >= 1
            ? value
            : ToolErrors.Argument($"参数 {Depth} 要写成不小于 1 的整数，收到 {text}。");
    }

    /// <summary>解析条目类型。缺省为全部，未知值拒绝。</summary>
    private static ErrorOr<DirectoryKind> ParseKind(string? text) =>
        string.IsNullOrWhiteSpace(text)
            ? DirectoryKind.All
            : text.Trim().ToLowerInvariant() switch
            {
                "all" => DirectoryKind.All,
                "file" or "files" => DirectoryKind.File,
                "directory" or "directories" => DirectoryKind.Directory,
                _ => ToolErrors.Argument($"参数 {Kind} 只支持 all、file 或 directory，收到 {text}。"),
            };
}
