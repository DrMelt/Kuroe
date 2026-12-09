using System.Globalization;

using ErrorOr;
using Kuroe.Host.Platform;
using Files.Shared;
using Kuroe.Host.Ability.Tool.FileAccess.Output;
using Kuroe.Host.Ability.Tool.FileAccess.Shared;

namespace Kuroe.Host.Ability.Tool.Implementation.File;

/// <summary>读取路径基准目录内文本文件指定行号范围的工具。路径解析后必须落回工作路径内。</summary>
public sealed class ReadFileTool : ITool
{
    private const string PathName = "path";
    private const string Tail = "tail";
    private const string Raw = "raw";
    private const string LineNumbers = "lineNumbers";

    private readonly IFileScope _scope;

    /// <summary>读取单个文件指定行号范围。</summary>
    public static ToolDefinition Definition { get; } = new(
        new ToolPath("file/read/ReadFile"),
        $"读取路径基准目录内文本文件指定行号范围的内容，行尾保留文件原有的换行符；以终止符结尾的文件在末尾还有一个空行。正文总字符缺省 {ReadLimits.DefaultCharacters}，最多 {ReadLimits.MaximumCharacters}；单行行长缺省 {ReadLimits.DefaultLineCharacters} 字符，超出时截断并丢弃终止符。输出文本以 {MarkedText.Begin} 与 {MarkedText.End} 包住，结束标记不额外添加换行；文件没有内容时只返回提示，不带范围标记。起始行超出文件行数时拒绝，到达文件尾时在正文前注明实际范围。{Tail} 读取末尾行，{Raw} 按原文读取，二者与 {LineRange.FromName}、{LineRange.ToName} 互斥。",
        [
            new ToolParameter(new ToolName(PathName), "相对路径基准目录的文件路径", Required: true, Path: true, PathAccess: FileTools.PathAccess),
            new ToolParameter(new ToolName(LineRange.FromName), "起始行号，数字，缺省 1"),
            new ToolParameter(new ToolName(LineRange.ToName), "结束行号，数字，缺省读到文件尾"),
            new ToolParameter(new ToolName(Tail), $"读取末尾行数，数字，与 {LineRange.FromName}、{LineRange.ToName} 互斥"),
            new ToolParameter(new ToolName(Raw), $"按原文读取，不逐行处理，忽略 {LineNumbers} 与 {ReadLimits.MaxLineCharsName}，与 {LineRange.FromName}、{LineRange.ToName}、{Tail} 互斥", Flag: true),
            new ToolParameter(new ToolName(LineNumbers), "是否在每行前输出行号，布尔，缺省为真；为假时只输出行内容与原始换行符", Flag: true),
            new ToolParameter(new ToolName(ReadLimits.MaxCharsName), $"正文总字符上限，数字，缺省 {ReadLimits.DefaultCharacters}，最大 {ReadLimits.MaximumCharacters}"),
            new ToolParameter(new ToolName(ReadLimits.MaxLineCharsName), $"单行行长上限，含终止符，数字，缺省 {ReadLimits.DefaultLineCharacters}"),
        ], [PathVariables.RootName],
        [
            new ToolParameterGroup([new ToolName(Tail), new ToolName(LineRange.FromName)]),
            new ToolParameterGroup([new ToolName(Tail), new ToolName(LineRange.ToName)]),
            new ToolParameterGroup([new ToolName(Raw), new ToolName(LineRange.FromName)]),
            new ToolParameterGroup([new ToolName(Raw), new ToolName(LineRange.ToName)]),
            new ToolParameterGroup([new ToolName(Raw), new ToolName(Tail)]),
        ],
        WorkingPath: "{root}")
    {
        ReturnSchema = FileToolSchemas.Read,
    };

    /// <summary>本载体的函数声明。</summary>
    public IReadOnlyList<ToolFunction> Functions { get; }

    /// <summary>用工作目录与文件访问实现建立载体。</summary>
    public ReadFileTool(string baseDirectory, IWorkspaceFiles files)
        : this(ToolBinding.Root(baseDirectory), Definition, files)
    {
    }

    /// <summary>用执行绑定、工具定义与文件访问实现建立载体，工作路径与路径变量按定义解析。</summary>
    public ReadFileTool(ToolBinding binding, ToolDefinition definition, IWorkspaceFiles files)
        : this(FileTools.Scope(binding, definition, files))
    {
    }

    /// <summary>用已建立的文件访问作用域建立载体。</summary>
    public ReadFileTool(IFileScope scope)
    {
        _scope = scope;
        Functions = [Definition.BindData(Read, scope.Paths)];
    }

    /// <summary>读取指定文本文件指定行号范围的内容，缺省每行带行号并保留行尾终止符，按字符上限截断；错误与拒绝以 ErrorOr 表达。行号从 1 起，结束行省略或超出文件长度时读到文件尾。</summary>
    private ErrorOr<ToolPayload> Read(ToolArguments arguments)
    {
        string path = arguments.RequiredText(new ToolName(PathName));

        ErrorOr<ReadLimits> limits = ReadLimits.Parse(arguments);
        if (limits.IsError)
        {
            return limits.ErrorsOrEmptyList;
        }

        bool lineNumbers = arguments.Flag(new ToolName(LineNumbers)) ?? true;
        if (arguments.Flag(new ToolName(Raw)) == true)
        {
            ErrorOr<string> raw = _scope.ReadRaw(path, limits.Value.Characters, "ListDirectory");
            if (raw.IsError)
            {
                return raw.ErrorsOrEmptyList;
            }

            bool truncated = raw.Value.Length > limits.Value.Characters;
            string text = truncated ? raw.Value[..limits.Value.Characters] : raw.Value;

            return ToolDataJson.Payload(
                new FileReadRawData(path, text, truncated)
                {
                    Summary = new RawText(raw.Value, limits.Value.Characters).ToString(),
                },
                FileToolJson.Default.FileReadRawData);
        }

        ErrorOr<int?> tail = ParseTail(arguments.Text(new ToolName(Tail)));
        if (tail.IsError)
        {
            return tail.ErrorsOrEmptyList;
        }

        if (tail.Value is { } count)
        {
            ErrorOr<SourceLineReadResult> readTail = _scope.ReadTail(
                path,
                count,
                limits.Value.Characters,
                limits.Value.LineCharacters,
                "ListDirectory");
            if (readTail.IsError)
            {
                return readTail.ErrorsOrEmptyList;
            }

            return Lines(
                path,
                readTail.Value,
                readTail.Value.Lines.Count > 0 ? readTail.Value.Lines[0].Number : 1,
                readTail.Value.Lines.Count > 0 ? readTail.Value.Lines[^1].Number : null,
                new TailText(readTail.Value, lineNumbers, limits.Value.Characters).ToString());
        }

        ErrorOr<LineRange> range = LineRange.Parse(arguments, 1, null);
        if (range.IsError)
        {
            return range.ErrorsOrEmptyList;
        }

        ErrorOr<SourceLineReadResult> read = _scope.ReadRange(
            path,
            range.Value.From,
            range.Value.To,
            limits.Value.Characters,
            limits.Value.LineCharacters,
            "ListDirectory");
        if (read.IsError)
        {
            return read.ErrorsOrEmptyList;
        }

        return Lines(
            path,
            read.Value,
            range.Value.From,
            range.Value.To,
            new ReadRangeText(read.Value, lineNumbers, limits.Value.Characters).ToString());
    }

    /// <summary>把按行读取的结果写成结构化 data。</summary>
    private static ToolPayload Lines(
        string path,
        SourceLineReadResult read,
        int from,
        int? to,
        string summary)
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
            read.Truncated || read.Lines.Any(line => line.Truncated))
        {
            Summary = summary,
        };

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