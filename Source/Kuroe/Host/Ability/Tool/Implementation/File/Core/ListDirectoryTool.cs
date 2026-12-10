using System.Globalization;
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
using Kuroe.Host.Ability.Tool.FileAccess;
using Kuroe.Host.Ability.Tool.FileAccess.Shared;
using Kuroe.Host.Platform;


namespace Kuroe.Host.Ability.Tool.Implementation.File;

/// <summary>列出路径基准目录内目录条目的工具。路径解析后必须落回工作路径内。</summary>
public sealed class ListDirectoryTool : ITool
{
    private const string PathName = "path";
    private const string Include = "include";
    private const string Exclude = "exclude";
    private const string Recursive = "recursive";
    private const string Depth = "depth";
    private const string Kind = "kind";

    private readonly IFileScope _scope;
    private readonly DirectoryWalker _walker;

    /// <summary>列出目录条目。</summary>
    public static ToolDefinition Definition { get; } = ToolDefinition.WithData(
        new ToolPath("file/read/ListDirectory"),
        $"列出路径基准目录内一个目录的条目。缺省只列直接子项，{Recursive} 为真或给出 {Depth} 时递归。名称筛选只匹配文件名或目录名，* 匹配任意字符，? 匹配一个字符，区分大小写。包含模式只筛选输出条目，排除模式命中目录时整棵子树不再进入。条目最多返回 {DirectoryListingLimit.MaxEntries} 条，超出时截断并在 data 中给出总数与截断标记。",
        [
            ToolParameterFactory.Text(new ToolName(PathName), "相对路径基准目录的目录路径，缺省为路径基准目录"),
            ToolParameterFactory.TextList(new ToolName(Include), "只包含名称匹配的条目，支持 * 与 ?，区分大小写，省略时不限制"),
            ToolParameterFactory.TextList(new ToolName(Exclude), "排除名称匹配的条目，支持 * 与 ?，区分大小写，目录命中时整棵子树排除"),
            ToolParameterFactory.Flag(new ToolName(Recursive), "递归列出全部层级，布尔，缺省为假", defaultFlag: false),
            ToolParameterFactory.Text(new ToolName(Depth), $"最大层级，1 只列直接子项，2 包含下一层，与 {Recursive} 互斥"),
            ToolParameterFactory.Text(new ToolName(Kind), "条目类型，all、file 或 directory，缺省 all"),
        ],
        FileToolJson.Default.FileListData,
        [PathVariables.RootName],
        [new ToolParameterGroup([new ToolName(Recursive), new ToolName(Depth)])],
        workingPath: "{root}",
        pathPolicy: new([new ToolPathRule(new ToolName(PathName), FileTools.PathAccess)]));

    /// <summary>本载体的函数声明。</summary>
    public IReadOnlyList<ToolFunction> Functions { get; }

    /// <summary>用工作目录与文件访问实现建立载体。</summary>
    public ListDirectoryTool(string baseDirectory, IWorkspaceFiles files)
        : this(ToolBinding.Root(baseDirectory), Definition, files)
    {
    }

    /// <summary>用执行绑定、工具定义与文件访问实现建立载体，工作路径与路径变量按定义解析。</summary>
    public ListDirectoryTool(ToolBinding binding, ToolDefinition definition, IWorkspaceFiles files)
        : this(FileTools.Scope(binding, definition, files), files)
    {
    }

    /// <summary>用已建立的文件访问作用域与文件访问实现建立载体。</summary>
    public ListDirectoryTool(IFileScope scope, IWorkspaceFiles files)
    {
        _scope = scope;
        _walker = new DirectoryWalker(scope, files, FileTools.PathAccess);
        Functions = [Definition.BindData(List, scope.Paths)];
    }

    /// <summary>列出目录条目，按相对路径序数排序并标注目录；错误与拒绝以 ErrorOr 表达。</summary>
    private ErrorOr<ToolPayload> List(ToolArguments arguments)
    {
        string path = arguments.Text(new ToolName(PathName)) ?? string.Empty;

        ErrorOr<int?> depth = ParseDepth(arguments.Text(new ToolName(Depth)));
        if (depth.IsError)
        {
            return depth.ErrorsOrEmptyList;
        }

        ErrorOr<DirectoryKind> kind = ParseKind(arguments.Text(new ToolName(Kind)));
        if (kind.IsError)
        {
            return kind.ErrorsOrEmptyList;
        }

        ErrorOr<FileFilter> filter = FileFilter.Create(
            arguments.List(new ToolName(Include)),
            arguments.List(new ToolName(Exclude)));
        if (filter.IsError)
        {
            return filter.ErrorsOrEmptyList;
        }

        bool recursive = arguments.Flag(new ToolName(Recursive)) == true;
        int? effectiveDepth = depth.Value ?? (recursive ? null : 1);

        ErrorOr<IReadOnlyList<DirectoryTreeEntry>> entries =
            _walker.Walk(path, effectiveDepth, kind.Value, filter.Value);
        if (entries.IsError)
        {
            return entries.ErrorsOrEmptyList;
        }

        int totalEntries = entries.Value.Count;
        FileListData data = new(
            _scope.Display(path),
            [
                .. entries.Value
                    .Take(DirectoryListingLimit.MaxEntries)
                    .Select(entry => new FileEntryData(
                        entry.RelativePath,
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
