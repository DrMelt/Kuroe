using ErrorOr;
using FileSystem.Contract;
using Kuroe.Host.Ability.Tool.Surface.Contract.ErrorModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.Result;
using Kuroe.Host.Ability.Tool.Surface.Contract.Tool;
using Kuroe.Host.Ability.Tool.FileAccess;
using Kuroe.Host.Ability.Tool.FileAccess.Contract;
using Kuroe.Host.Platform;

namespace Kuroe.Host.Ability.Tool.Implementation.Source;

/// <summary>按目录列出程序随附源码与文档路径的工具。只读，路径解析后必须落回导出目录内。</summary>
public sealed class ListSourceDirectoryTool(IFileScope scope)
{
    private const string PathName = "path";

    /// <summary>用导出目录与文件访问实现建立工具。</summary>
    public ListSourceDirectoryTool(string sourceDirectory, IWorkspaceFiles files)
        : this(new FileScope(WorkspacePath.Absolute(sourceDirectory), "导出目录", files))
    {
    }

    /// <summary>列出导出目录内一个目录的直接子项。</summary>
    public static ToolDefinition Definition { get; } = ToolDefinition.WithData(
        new ToolPath("source/ListSourceDirectory"),
        $"列出导出目录内一个目录的直接子项。条目最多返回 {DirectoryListingLimit.MaxEntries} 条，超出时截断并在 data 中给出总数与截断标记。",
        ToolInputSchema.FromType(SourceToolJson.Default.ListSourceDirectoryInput),
        SourceToolJson.Default.SourceListData);

    /// <summary>本工具的函数。</summary>
    public ToolFunction Function { get; } =
        ToolFunction.Bind(Definition, SourceToolJson.Default.ListSourceDirectoryInput, input => List(scope, input));

    /// <summary>导出目录内一个目录的直接子项，按名字序数排序并标注目录，超上限截断。</summary>
    private static ErrorOr<ToolPayload> List(IFileScope scope, ListSourceDirectoryInput input)
    {
        ErrorOr<PathArgument> created = string.IsNullOrEmpty(input.Path)
            ? PathArgument.Root
            : PathArgument.Create(input.Path, PathName);
        if (created.IsError)
        {
            return ToolErrors.Argument(created.FirstError.Description);
        }

        PathArgument path = created.Value;

        ErrorOr<IResolvedDirectory> directory = scope.Directory(path, "ReadSourceFile");
        if (directory.IsError)
        {
            return directory.ErrorsOrEmptyList;
        }

        ErrorOr<IReadOnlyList<DirectoryEntry>> entries = directory.Value.Entries();
        if (entries.IsError)
        {
            return entries.ErrorsOrEmptyList;
        }

        int totalEntries = entries.Value.Count;
        SourceListData data = new(
            scope.Root.Value,
            scope.RelativePath(directory.Value.Path),
            [
                .. entries.Value
                    .Take(DirectoryListingLimit.MaxEntries)
                    .Select(entry => new SourceEntryData(
                        scope.RelativePath(ResolvedPath.FromAbsolute(
                            Path.Combine(directory.Value.Path.Value, entry.Name))),
                        entry.IsDirectory ? SourceEntryKind.Directory : SourceEntryKind.File)),
            ],
            totalEntries,
            totalEntries > DirectoryListingLimit.MaxEntries);

        return ToolDataJson.Payload(data, SourceToolJson.Default.SourceListData);
    }
}