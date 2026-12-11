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
        $"读取导出目录内源码或文档指定行号范围的内容。data 的 lines 逐行给出 number、text、terminator 与 truncated，from、to 为请求范围，toBeyondEnd 表示结束行超出文件尾，truncated 表示内容因字符预算被截断。正文总字符缺省 {ReadLimits.DefaultCharacters}，最多 {ReadLimits.MaximumCharacters}；单行行长缺省 {ReadLimits.DefaultLineCharacters} 字符，超出时截断并丢弃终止符。起始行超出文件行数时拒绝。",
        ToolInputSchema.FromType(SourceToolJson.Default.ReadSourceFileInput),
        SourceToolJson.Default.SourceReadData);

    /// <summary>本工具的函数。</summary>
    public ToolFunction Function { get; } =
        Definition.BindData(SourceToolJson.Default.ReadSourceFileInput, input => Read(scope, input));

    /// <summary>读取导出目录内文件指定行号范围的内容，缺省每行带行号并保留行尾终止符，按字符上限截断；错误与拒绝以 ErrorOr 表达。行号从 1 起，结束行省略或超出文件长度时读到文件尾。</summary>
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