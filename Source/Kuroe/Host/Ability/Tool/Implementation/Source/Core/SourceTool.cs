using ErrorOr;
using Files.Shared;
using Kuroe.Host.Ability.Tool.Contract.Shared.Errors;
using Kuroe.Host.Ability.Tool.Contract.Shared.Paths;
using Kuroe.Host.Ability.Tool.Contract.Shared.Results;
using Kuroe.Host.Ability.Tool.Contract.Shared.Tools;
using Kuroe.Host.Ability.Tool.FileAccess;
using Kuroe.Host.Ability.Tool.FileAccess.Shared;
using Kuroe.Host.Platform;

namespace Kuroe.Host.Ability.Tool.Implementation.Source;

/// <summary>导出资料的查阅工具：按目录列出程序随附的源码与文档路径，按行号范围读取原文。
/// 只读，路径解析后必须落回导出目录内。</summary>
/// <param name="sourceDirectory">随程序导出的源码与文档目录。</param>
/// <param name="files">文件访问实现。</param>
public sealed class SourceTool(string sourceDirectory, IWorkspaceFiles files) : ITool
{
    private const string PathName = "path";

    /// <summary>列出导出目录内一个目录的直接子项。</summary>
    private static readonly ToolDefinition ListSourceDirectory = ToolDefinition.WithData(
        new ToolPath("source/ListSourceDirectory"),
        $"列出导出目录内一个目录的直接子项。条目最多返回 {DirectoryListingLimit.MaxEntries} 条，超出时截断并在 data 中给出总数与截断标记。",
        ToolInputSchema.FromType(SourceToolJson.Default.ListSourceDirectoryInput),
        SourceToolJson.Default.SourceListData);

    /// <summary>读取导出目录内文件指定行号范围。</summary>
    private static readonly ToolDefinition ReadSourceFile = ToolDefinition.WithData(
        new ToolPath("source/ReadSourceFile"),
        $"读取导出目录内源码或文档指定行号范围的内容。data 的 lines 逐行给出 number、text、terminator 与 truncated，from、to 为请求范围，toBeyondEnd 表示结束行超出文件尾，truncated 表示内容因字符预算被截断。正文总字符缺省 {ReadLimits.DefaultCharacters}，最多 {ReadLimits.MaximumCharacters}；单行行长缺省 {ReadLimits.DefaultLineCharacters} 字符，超出时截断并丢弃终止符。起始行超出文件行数时拒绝。",
        ToolInputSchema.FromType(SourceToolJson.Default.ReadSourceFileInput),
        SourceToolJson.Default.SourceReadData);

    /// <summary>本载体的函数声明。</summary>
    public IReadOnlyList<ToolFunction> Functions { get; } =
        Declare(new FileScope(WorkspacePath.Absolute(sourceDirectory), "导出目录", files));

    /// <summary>把各定义绑上导出目录的调用体。</summary>
    private static IReadOnlyList<ToolFunction> Declare(FileScope scope) =>
    [
        ListSourceDirectory.BindData(SourceToolJson.Default.ListSourceDirectoryInput, input => List(scope, input)),
        ReadSourceFile.BindData(SourceToolJson.Default.ReadSourceFileInput, input => Read(scope, input)),
    ];

    /// <summary>导出目录内一个目录的直接子项，按名字序数排序并标注目录，超上限截断。</summary>
    private static ErrorOr<ToolPayload> List(FileScope scope, ListSourceDirectoryInput input)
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
            scope.Display(path),
            [
                .. entries.Value
                    .Take(DirectoryListingLimit.MaxEntries)
                    .Select(entry => new SourceEntryData(
                        entry.Name,
                        entry.IsDirectory ? SourceEntryKind.Directory : SourceEntryKind.File)),
            ],
            totalEntries,
            totalEntries > DirectoryListingLimit.MaxEntries);

        return ToolDataJson.Payload(data, SourceToolJson.Default.SourceListData);
    }

    /// <summary>读取导出目录内文件指定行号范围的内容，缺省每行带行号并保留行尾终止符，按字符上限截断；错误与拒绝以 ErrorOr 表达。行号从 1 起，结束行省略或超出文件长度时读到文件尾。</summary>
    private static ErrorOr<ToolPayload> Read(FileScope scope, ReadSourceFileInput input)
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

        ErrorOr<LineRange> range = LineRange.Parse(input.From, input.To, 1, null);
        if (range.IsError)
        {
            return range.ErrorsOrEmptyList;
        }

        ErrorOr<ReadLimits> limits = ReadLimits.Parse(input.MaxChars, input.MaxLineChars);
        if (limits.IsError)
        {
            return limits.ErrorsOrEmptyList;
        }

        ErrorOr<IResolvedFile> file = scope.File(path, "ListSourceDirectory");
        if (file.IsError)
        {
            return file.ErrorsOrEmptyList;
        }

        ErrorOr<SourceLineReadResult> read = file.Value.ReadRange(
            range.Value.From,
            range.Value.To,
            limits.Value.Characters,
            limits.Value.LineCharacters);
        if (read.IsError)
        {
            return read.ErrorsOrEmptyList;
        }

        SourceReadData data = new(
            input.Path,
            range.Value.From,
            range.Value.To,
            [
                .. read.Value.Lines.Select(line => new SourceLineData(
                    line.Number,
                    line.Text,
                    line.Terminator?.Value,
                    line.Truncated)),
            ],
            read.Value.ToBeyondEnd,
            read.Value.Truncated || read.Value.Lines.Any(line => line.Truncated));

        return ToolDataJson.Payload(data, SourceToolJson.Default.SourceReadData);
    }
}
