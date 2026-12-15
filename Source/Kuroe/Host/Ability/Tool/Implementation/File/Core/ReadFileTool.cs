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

/// <summary>读取路径基准目录内文本文件指定行号范围的工具。路径解析后必须落回工作路径内。</summary>
public sealed class ReadFileTool
{
    private const string PathName = "path";
    private const string Tail = "tail";

    private readonly IFileScope _scope;

    /// <summary>读取单个文件指定行号范围。</summary>
    public static ToolDefinition Definition { get; } = ToolDefinition.WithData(
        new ToolPath("file/read/ReadFile"),
        $"读取路径基准目录内文本文件指定行号范围的内容。data 的 from 是文本起始行号，to 是 text 覆盖到的最后一行，字符预算截断时该行可能只有前缀，空文件时两者均为 1，text 给出范围内的原文，toBeyondEnd 表示结束行超出文件尾，字符预算先触发时为假，truncated 表示内容因字符预算被截断。正文总字符缺省 {ReadLimits.DefaultCharacters}，最多 {ReadLimits.MaximumCharacters}；起始行超出文件行数时拒绝。{Tail} 读取末尾行，与 {LineRange.FromName}、{LineRange.ToName} 互斥。",
        ToolInputSchema.FromType(FileToolJson.Default.ReadFileInput),
        FileToolJson.Default.FileReadData,
        variables: [PathVariables.RootName]);

    /// <summary>本工具的函数。</summary>
    public ToolFunction Function { get; }

    /// <summary>用工作目录与文件访问实现建立工具。</summary>
    public ReadFileTool(string workspaceRoot, IWorkspaceFiles files)
        : this(FileTools.Scope(workspaceRoot, files))
    {
    }

    /// <summary>用执行绑定与文件访问实现建立工具，工作路径与路径变量按文件工具实现解析。</summary>
    public ReadFileTool(ToolBinding binding, string workspaceRoot, IWorkspaceFiles files)
        : this(FileTools.Scope(binding, workspaceRoot, files))
    {
    }

    /// <summary>用已建立的文件访问作用域建立工具。</summary>
    public ReadFileTool(IFileScope scope)
    {
        _scope = scope;
        Function = ToolFunction.Bind(Definition, FileToolJson.Default.ReadFileInput, Read);
    }

    /// <summary>读取指定文本文件指定行号范围的内容，返回范围内原文，按字符上限截断；错误与拒绝以 ErrorOr 表达。行号从 1 起，结束行省略或超出文件长度时读到文件尾。</summary>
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

        ErrorOr<ReadLimits> limits = ReadLimits.Parse(input.MaxChars);
        if (limits.IsError)
        {
            return limits.ErrorsOrEmptyList;
        }

        bool tailGiven = input.Tail is not null;
        bool fromGiven = input.From is not null;
        bool toGiven = input.To is not null;

        Error? conflict =
            ToolArgumentRules.Exclusive((Tail, tailGiven), (LineRange.FromName, fromGiven))
            ?? ToolArgumentRules.Exclusive((Tail, tailGiven), (LineRange.ToName, toGiven));
        if (conflict is { } rejected)
        {
            return rejected;
        }

        ErrorOr<int?> tail = ParseTail(input.Tail);
        if (tail.IsError)
        {
            return tail.ErrorsOrEmptyList;
        }

        LineRange? range = null;
        if (tail.Value is null)
        {
            ErrorOr<LineRange> requested = LineRange.Parse(input.From, input.To, 1, null);
            if (requested.IsError)
            {
                return requested.ErrorsOrEmptyList;
            }

            range = requested.Value;
        }

        ErrorOr<IResolvedFile> file = _scope.File(path);
        if (file.IsError)
        {
            return file.ErrorsOrEmptyList;
        }

        if (tail.Value is { } count)
        {
            ErrorOr<SourceLineReadResult> readTail = file.Value.ReadTail(
                count,
                limits.Value.Characters);
            if (readTail.IsError)
            {
                return readTail.ErrorsOrEmptyList;
            }

            return Payload(file.Value.Path, readTail.Value);
        }

        LineRange selected = range!.Value;
        ErrorOr<SourceLineReadResult> read = file.Value.ReadRange(
            selected.From,
            selected.To,
            limits.Value.Characters);
        if (read.IsError)
        {
            return read.ErrorsOrEmptyList;
        }

        return Payload(file.Value.Path, read.Value);
    }

    /// <summary>把读取结果写成原文 data。</summary>
    private ToolPayload Payload(ResolvedPath path, SourceLineReadResult read)
    {
        FileReadData data = new(
            _scope.Root.Value,
            _scope.RelativePath(path),
            read.FirstLine,
            read.LastLine,
            read.Text,
            read.ToBeyondEnd,
            read.Truncated);

        return ToolDataJson.Payload(data, FileToolJson.Default.FileReadData);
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