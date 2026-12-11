using System.Globalization;
using ErrorOr;
using Files.Shared;
using Kuroe.Host.Ability.Tool.Contract;
using Kuroe.Host.Ability.Tool.Contract.Shared.Errors;
using Kuroe.Host.Ability.Tool.Contract.Shared.Paths;
using Kuroe.Host.Ability.Tool.Contract.Shared.Results;
using Kuroe.Host.Ability.Tool.Contract.Shared.Tools;
using Kuroe.Host.Ability.Tool.FileAccess.Shared;
using Kuroe.Host.Platform;


namespace Kuroe.Host.Ability.Tool.Implementation.File;

/// <summary>读取路径基准目录内文本文件指定行号范围的工具。路径解析后必须落回工作路径内。</summary>
public sealed class ReadFileTool : ITool
{
    private const string PathName = "path";
    private const string Tail = "tail";
    private const string Raw = "raw";

    private readonly IFileScope _scope;

    /// <summary>读取单个文件指定行号范围。</summary>
    public static ToolDefinition Definition { get; } = ToolDefinition.WithData(
        new ToolPath("file/read/ReadFile"),
        $"读取路径基准目录内文本文件指定行号范围的内容。data 的 lines 逐行给出 number、text、terminator 与 truncated，from、to 为请求范围，toBeyondEnd 表示结束行超出文件尾，truncated 表示内容因字符预算被截断。正文总字符缺省 {ReadLimits.DefaultCharacters}，最多 {ReadLimits.MaximumCharacters}；单行行长缺省 {ReadLimits.DefaultLineCharacters} 字符，超出时截断并丢弃终止符。起始行超出文件行数时拒绝。{Tail} 读取末尾行，{Raw} 按原文读取，二者与 {LineRange.FromName}、{LineRange.ToName} 互斥。",
        ToolInputSchema.FromType(FileToolJson.Default.ReadFileInput),
        FileReadDataSchema.Read,
        variables: [PathVariables.RootName]);

    /// <summary>本载体的函数声明。</summary>
    public IReadOnlyList<ToolFunction> Functions { get; }

    /// <summary>用工作目录与文件访问实现建立载体。</summary>
    public ReadFileTool(string workspaceRoot, IWorkspaceFiles files)
        : this(FileTools.Scope(workspaceRoot, files))
    {
    }

    /// <summary>用执行绑定与文件访问实现建立载体，工作路径与路径变量按文件工具实现解析。</summary>
    public ReadFileTool(ToolBinding binding, string workspaceRoot, IWorkspaceFiles files)
        : this(FileTools.Scope(binding, workspaceRoot, files))
    {
    }

    /// <summary>用已建立的文件访问作用域建立载体。</summary>
    public ReadFileTool(IFileScope scope)
    {
        _scope = scope;
        Functions = [Definition.BindData(FileToolJson.Default.ReadFileInput, Read)];
    }

    /// <summary>读取指定文本文件指定行号范围的内容，保留行尾终止符，按字符上限截断；错误与拒绝以 ErrorOr 表达。行号从 1 起，结束行省略或超出文件长度时读到文件尾。</summary>
    private ErrorOr<ToolPayload> Read(ReadFileInput input)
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

        ErrorOr<ReadLimits> limits = ReadLimits.Parse(input.MaxChars, input.MaxLineChars);
        if (limits.IsError)
        {
            return limits.ErrorsOrEmptyList;
        }

        bool raw = input.Raw;
        bool tailGiven = input.Tail is not null;
        bool fromGiven = input.From is not null;
        bool toGiven = input.To is not null;

        Error? conflict =
            ToolArgumentRules.Exclusive((Tail, tailGiven), (LineRange.FromName, fromGiven))
            ?? ToolArgumentRules.Exclusive((Tail, tailGiven), (LineRange.ToName, toGiven))
            ?? ToolArgumentRules.Exclusive((Raw, raw), (LineRange.FromName, fromGiven))
            ?? ToolArgumentRules.Exclusive((Raw, raw), (LineRange.ToName, toGiven))
            ?? ToolArgumentRules.Exclusive((Raw, raw), (Tail, tailGiven));
        if (conflict is { } rejected)
        {
            return rejected;
        }

        if (raw)
        {
            ErrorOr<IResolvedFile> rawFile = _scope.File(path);
            if (rawFile.IsError)
            {
                return rawFile.ErrorsOrEmptyList;
            }

            ErrorOr<string> rawText = rawFile.Value.ReadRaw(limits.Value.Characters);
            if (rawText.IsError)
            {
                return rawText.ErrorsOrEmptyList;
            }

            bool truncated = rawText.Value.Length > limits.Value.Characters;
            string text = truncated ? rawText.Value[..limits.Value.Characters] : rawText.Value;

            return ToolDataJson.Payload(
                new FileReadRawData(input.Path, text, truncated),
                FileToolJson.Default.FileReadRawData);
        }

        ErrorOr<int?> tail = ParseTail(input.Tail);
        if (tail.IsError)
        {
            return tail.ErrorsOrEmptyList;
        }

        if (tail.Value is { } count)
        {
            ErrorOr<IResolvedFile> tailFile = _scope.File(path);
            if (tailFile.IsError)
            {
                return tailFile.ErrorsOrEmptyList;
            }

            ErrorOr<SourceLineReadResult> readTail = tailFile.Value.ReadTail(
                count,
                limits.Value.Characters,
                limits.Value.LineCharacters);
            if (readTail.IsError)
            {
                return readTail.ErrorsOrEmptyList;
            }

            return Lines(
                input.Path,
                readTail.Value,
                readTail.Value.Lines.Count > 0 ? readTail.Value.Lines[0].Number : 1,
                readTail.Value.Lines.Count > 0 ? readTail.Value.Lines[^1].Number : null);
        }

        ErrorOr<LineRange> range = LineRange.Parse(input.From, input.To, 1, null);
        if (range.IsError)
        {
            return range.ErrorsOrEmptyList;
        }

        ErrorOr<IResolvedFile> file = _scope.File(path);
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

        return Lines(
            input.Path,
            read.Value,
            range.Value.From,
            range.Value.To);
    }

    /// <summary>把按行读取的结果写成结构化 data。</summary>
    private static ToolPayload Lines(
        string path,
        SourceLineReadResult read,
        int from,
        int? to)
    {
        FileReadLinesData data = new(
            path,
            from,
            to,
            [
                .. read.Lines.Select(line => new FileReadLineData(
                    line.Number,
                    line.Text,
                    line.Terminator?.Value,
                    line.Truncated)),
            ],
            read.ToBeyondEnd,
            read.Truncated || read.Lines.Any(line => line.Truncated));

        return ToolDataJson.Payload(data, FileToolJson.Default.FileReadLinesData);
    }

    /// <summary>解析尾部行数。省略时为空，非数字与非正数拒绝。</summary>
    private static ErrorOr<int?> ParseTail(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return (int?)null;
        }

        return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) && value > 0
            ? value
            : ToolErrors.Argument($"参数 {Tail} 要写成大于 0 的整数，收到 {text}。");
    }
}
