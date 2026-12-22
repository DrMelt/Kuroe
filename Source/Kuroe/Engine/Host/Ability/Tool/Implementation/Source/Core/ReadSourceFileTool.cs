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

/// <summary>按行号范围读取程序随附源码与文档原文的工具。只读，路径解析后必须落回导出目录内。</summary>
public sealed class ReadSourceFileTool(IFileScope scope)
{
    private const string PathName = "path";

    /// <summary>用导出目录与文件访问实现建立工具。</summary>
    public ReadSourceFileTool(string sourceDirectory, IWorkspaceFiles files)
        : this(new FileScope(WorkspacePath.Absolute(sourceDirectory), "导出目录", files))
    {
    }

    /// <summary>读取导出目录内文件指定行号范围。</summary>
    public static ToolDefinition Definition { get; } = ToolDefinition.WithData(
        new ToolPath("source/ReadSourceFile"),
        $"读取导出目录内源码或文档指定行号范围的内容。data 的 from 是文本起始行号，to 是 text 覆盖到的最后一行，字符预算截断时该行可能只有前缀，空文件时两者均为 1，text 给出范围内的原文，toBeyondEnd 表示结束行超出文件尾，字符预算先触发时为假，truncated 表示内容因字符预算被截断。正文总字符缺省 {ReadLimits.DefaultCharacters}，最多 {ReadLimits.MaximumCharacters}；起始行超出文件行数时拒绝。",
        ToolInputSchema.FromType(SourceToolJson.Default.ReadSourceFileInput),
        SourceToolJson.Default.SourceReadData);

    /// <summary>本工具的函数。</summary>
    public ToolFunction Function { get; } =
        ToolFunction.Bind(Definition, SourceToolJson.Default.ReadSourceFileInput, input => Read(scope, input));

    /// <summary>读取导出目录内文件指定行号范围的内容，返回范围内原文，按字符上限截断；错误与拒绝以 ErrorOr 表达。行号从 1 起，结束行省略或超出文件长度时读到文件尾。</summary>
    private static ErrorOr<ToolPayload> Read(IFileScope scope, ReadSourceFileInput input)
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

        ErrorOr<LineRange> range = LineRange.Resolve(input.From, input.To, 1, null);
        if (range.IsError)
        {
            return range.ErrorsOrEmptyList;
        }

        ErrorOr<ReadLimits> limits = ReadLimits.Resolve(input.MaxChars);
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
            limits.Value.Characters);
        if (read.IsError)
        {
            return read.ErrorsOrEmptyList;
        }

        SourceReadData data = new(
            scope.Root.Value,
            scope.RelativePath(file.Value.Path),
            read.Value.FirstLine,
            read.Value.LastLine,
            read.Value.Text,
            read.Value.ToBeyondEnd,
            read.Value.Truncated);

        return ToolDataJson.Payload(data, SourceToolJson.Default.SourceReadData);
    }
}