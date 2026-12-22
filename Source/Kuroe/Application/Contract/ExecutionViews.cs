using ErrorOr;

namespace Kuroe.Application.Contract;

/// <summary>一次执行的失败原因：错误码、说明与文本键值元数据。</summary>
public sealed record ExecutionFailure(
    string Code,
    string Message,
    IReadOnlyDictionary<string, string>? Metadata = null);

/// <summary>一次执行累计的模型请求用量。</summary>
public sealed record ExecutionUsage(int RequestCount, int RequestsWithoutUsage, TokenUsage Tokens)
{
    /// <summary>没有发起模型请求的形态。</summary>
    public static ExecutionUsage None { get; } = new(0, 0, TokenUsage.None);

    /// <summary>最近一次返回用量的请求的上下文 token 数。</summary>
    public long? ContextTokens { get; init; }
}

/// <summary>一次执行累计的模型 token 用量。</summary>
public sealed record TokenUsage(
    long? Input,
    long? Output,
    long? Total,
    long? CachedInput,
    long? Reasoning)
{
    /// <summary>没有取得任何用量的形态。</summary>
    public static TokenUsage None { get; } = new(null, null, null, null, null);

    /// <summary>是否取得请求级计数。</summary>
    public bool Known => Input is not null || Output is not null || Total is not null;
}

/// <summary>执行输入端口。</summary>
public sealed record ExecutionInputPort(
    PortName Name,
    ExecutionPortKind Kind,
    bool Required,
    string? DefaultText,
    string? Description = null);

/// <summary>执行端口取值的一段内容。</summary>
public sealed record ExecutionValuePart(string Text, string? Source = null, string? SourceKey = null);

/// <summary>一次执行在一个输入端口上取到的内容。</summary>
public sealed record ExecutionInputValue(
    PortName Port,
    string Text,
    string? Source,
    string? SourceKey = null)
{
    /// <summary>输入的多段内容。</summary>
    public IReadOnlyList<ExecutionValuePart> Parts { get; init; } = [];
}

/// <summary>执行输出端口。</summary>
public sealed record ExecutionOutputPort(
    PortName Name,
    ExecutionPortKind Kind,
    bool Required,
    bool CarriesTrigger,
    string? Description = null)
{
    /// <summary>端口产出方，默认由执行契约交回。</summary>
    public ExecutionOutputOrigin Origin { get; init; } = ExecutionOutputOrigin.Contract;
}

/// <summary>一次执行在一个输出端口上交回的值。</summary>
public sealed record ExecutionOutputValue(
    PortName Port,
    string? Text,
    bool Fires = true)
{
    /// <summary>端口的多段内容。</summary>
    public IReadOnlyList<ExecutionValuePart> Parts { get; init; } = [];
}

/// <summary>一次执行的产出：端口值或文本内容。</summary>
public sealed record ExecutionOutput(
    ExecutionOutputKind Kind,
    IReadOnlyList<ExecutionOutputValue> Values,
    string Content = "")
{
    /// <summary>按执行端口交回产出。</summary>
    public static ExecutionOutput FromPorts(IReadOnlyList<ExecutionOutputValue> values) =>
        new(ExecutionOutputKind.Ports, values);

    /// <summary>按文本交回产出。</summary>
    public static ExecutionOutput FromContent(string content) =>
        new(ExecutionOutputKind.Content, [], content);
}

/// <summary>本次执行已产出的端口值：契约段与执行器段分开保存。</summary>
public sealed record ExecutionOutputCache
{
    /// <summary>契约段：由执行契约交回的端口值。</summary>
    public IReadOnlyDictionary<PortName, ExecutionOutputValue> ContractOutputs { get; init; } =
        new Dictionary<PortName, ExecutionOutputValue>();

    /// <summary>执行器段：由执行器直接产出的端口值。</summary>
    public IReadOnlyDictionary<PortName, ExecutionOutputValue> ExecutorOutputs { get; init; } =
        new Dictionary<PortName, ExecutionOutputValue>();

    /// <summary>没有任何已产出端口的缓存。</summary>
    public static ExecutionOutputCache Empty { get; } = new();

    /// <summary>按产出方取一段已产出的端口值，键即端口名。</summary>
    public IReadOnlyDictionary<PortName, ExecutionOutputValue> OutputsOf(ExecutionOutputOrigin origin) =>
        origin == ExecutionOutputOrigin.Contract ? ContractOutputs : ExecutorOutputs;

    /// <summary>把端口值写入产出方对应的段，同端口覆盖，返回新的缓存。</summary>
    public ExecutionOutputCache WriteTo(
        ExecutionOutputOrigin origin,
        IReadOnlyList<ExecutionOutputValue> values) =>
        origin == ExecutionOutputOrigin.Contract
            ? this with { ContractOutputs = Overwrite(ContractOutputs, values) }
            : this with { ExecutorOutputs = Overwrite(ExecutorOutputs, values) };

    private static Dictionary<PortName, ExecutionOutputValue> Overwrite(
        IReadOnlyDictionary<PortName, ExecutionOutputValue> section,
        IReadOnlyList<ExecutionOutputValue> values)
    {
        Dictionary<PortName, ExecutionOutputValue> written = [];
        foreach ((PortName port, ExecutionOutputValue value) in section)
        {
            written[port] = value;
        }

        foreach (ExecutionOutputValue value in values)
        {
            written[value.Port] = value;
        }

        return written;
    }

    /// <summary>合并后的统一已产出视图。</summary>
    public IReadOnlyDictionary<PortName, ExecutionOutputValue> Produced
    {
        get
        {
            Dictionary<PortName, ExecutionOutputValue> produced = [];
            foreach ((PortName port, ExecutionOutputValue value) in ExecutorOutputs)
            {
                produced[port] = value;
            }

            foreach ((PortName port, ExecutionOutputValue value) in ContractOutputs)
            {
                produced[port] = value;
            }

            return produced;
        }
    }
}

/// <summary>一次执行的输出状态。</summary>
public sealed record ExecutionOutputState(ExecutionOutputCache Outputs)
{
    /// <summary>没有产出也没有上报的输出状态。</summary>
    public static ExecutionOutputState Empty { get; } = new(ExecutionOutputCache.Empty);
}

/// <summary>执行输出的完整性规则。</summary>
public static class ExecutionOutputRules
{
    /// <summary>按执行请求的输出端口声明序把已产出端口装配为最终产出。</summary>
    public static ExecutionOutput Assemble(ExecutionRequest request, ExecutionOutputCache outputs)
    {
        IReadOnlyDictionary<PortName, ExecutionOutputValue> produced = outputs.Produced;
        List<ExecutionOutputValue> values = [];
        foreach (ExecutionOutputPort port in request.OutputPorts)
        {
            if (produced.TryGetValue(port.Name, out ExecutionOutputValue? value))
            {
                values.Add(value);
            }
        }

        return ExecutionOutput.FromPorts(values);
    }

    /// <summary>执行请求声明而尚未产出的输出端口，按声明序。</summary>
    public static IReadOnlyList<ExecutionOutputPort> Missing(
        ExecutionRequest request,
        ExecutionOutputCache outputs) =>
        Missing(request, outputs.Produced.Keys);

    /// <summary>已产出的端口名里还缺的执行输出端口，按声明序。</summary>
    public static IReadOnlyList<ExecutionOutputPort> Missing(
        ExecutionRequest request,
        IEnumerable<PortName> produced)
    {
        HashSet<PortName> seen = [.. produced];

        return [.. request.OutputPorts.Where(port => !seen.Contains(port.Name))];
    }
}

/// <summary>一次执行的输入。</summary>
public sealed record ExecutionRequest(
    ExecutionOwnerId Owner,
    ExecutionStepId Step,
    ExecutorIdentity Executor,
    IReadOnlyList<ExecutionInputPort> InputPorts,
    IReadOnlyList<ExecutionInputValue> Inputs,
    IReadOnlyList<ExecutionOutputPort> OutputPorts);

/// <summary>过程记录的严重程度与格式常量。</summary>
public static class ProcessRecordFormats
{
    /// <summary>普通文本格式。</summary>
    public const string Plain = "kuroe.record.plain.v1";
}

/// <summary>过程记录中的一条。</summary>
public sealed record ProcessRecordEntry(
    DateTimeOffset At,
    ProcessRecordLevel Level,
    string Format,
    string Label,
    string Text,
    string Payload = "",
    ExecutionId? Execution = null)
{
    /// <summary>建立一条只有普通文本的记录。</summary>
    public ProcessRecordEntry(
        DateTimeOffset at,
        ProcessRecordLevel level,
        string label,
        string text,
        ExecutionId? execution = null)
        : this(at, level, ProcessRecordFormats.Plain, label, text, string.Empty, execution)
    {
    }
}

/// <summary>执行报告的种类标识，与各执行器报告解码器给出的种类一致。</summary>
public static class ExecutionReportKinds
{
    /// <summary>Llm 执行。</summary>
    public const string Llm = "llm";
    /// <summary>命令执行。</summary>
    public const string Command = "command";
    /// <summary>文件读取。</summary>
    public const string FileRead = "file.read";
    /// <summary>文件写入。</summary>
    public const string FileWrite = "file.write";
    /// <summary>输入等待。</summary>
    public const string Input = "input";
    /// <summary>审批等待。</summary>
    public const string Approval = "approval";
}

/// <summary>执行报告字段键，与各执行器报告解码器给出的字段键一致。</summary>
public static class ExecutionReportFields
{
    /// <summary>步骤。</summary>
    public const string Step = "step";
    /// <summary>提问。</summary>
    public const string Question = "question";
    /// <summary>已批准。</summary>
    public const string Approved = "approved";
    /// <summary>产出端口数。</summary>
    public const string OutputPorts = "outputPorts";
    /// <summary>等待耗时。</summary>
    public const string Waited = "waited";
    /// <summary>已收到回答。</summary>
    public const string Answered = "answered";
    /// <summary>回答字符数。</summary>
    public const string AnswerChars = "answerChars";
    /// <summary>程序。</summary>
    public const string Program = "program";
    /// <summary>参数。</summary>
    public const string Arguments = "arguments";
    /// <summary>工作目录。</summary>
    public const string WorkingDirectory = "workingDirectory";
    /// <summary>等待上限秒数。</summary>
    public const string TimeoutSeconds = "timeoutSeconds";
    /// <summary>已超时。</summary>
    public const string TimedOut = "timedOut";
    /// <summary>退出码。</summary>
    public const string ExitCode = "exitCode";
    /// <summary>耗时。</summary>
    public const string Elapsed = "elapsed";
    /// <summary>输出字符数。</summary>
    public const string OutputChars = "outputChars";
    /// <summary>已截断。</summary>
    public const string Truncated = "truncated";
    /// <summary>路径。</summary>
    public const string Path = "path";
    /// <summary>字节数。</summary>
    public const string Bytes = "bytes";
    /// <summary>字符数。</summary>
    public const string Chars = "chars";
    /// <summary>拒绝原因。</summary>
    public const string Rejection = "rejection";
    /// <summary>模型。</summary>
    public const string Model = "model";
    /// <summary>工具数。</summary>
    public const string Tools = "tools";
    /// <summary>是否有系统指令。</summary>
    public const string HasSystemPrompt = "hasSystemPrompt";
    /// <summary>请求次数。</summary>
    public const string Requests = "requests";
    /// <summary>token 用量。</summary>
    public const string Tokens = "tokens";
    /// <summary>上下文 token 数。</summary>
    public const string Context = "context";
    /// <summary>是否可恢复。</summary>
    public const string Resumable = "resumable";
}

/// <summary>执行报告字段的中性取值。</summary>
public abstract record ExecutionReportValue
{
    /// <summary>文本取值。</summary>
    public sealed record Text(string? Value) : ExecutionReportValue;

    /// <summary>是否标记。</summary>
    public sealed record Flag(bool Value) : ExecutionReportValue;

    /// <summary>计数取值。</summary>
    public sealed record Count(long? Value) : ExecutionReportValue;

    /// <summary>耗时取值。</summary>
    public sealed record Elapsed(TimeSpan? Value) : ExecutionReportValue;

    /// <summary>请求次数统计。</summary>
    public sealed record Requests(int Total, int WithoutUsage) : ExecutionReportValue;

    /// <summary>模型用量统计。</summary>
    public sealed record Tokens(
        long? Input,
        long? Output,
        long? Total,
        long? CachedInput,
        long? Reasoning) : ExecutionReportValue;

    /// <summary>上下文 token 数。</summary>
    public sealed record Context(long? Value) : ExecutionReportValue;

    /// <summary>文本列表。</summary>
    public sealed record Texts(IReadOnlyList<string> Values) : ExecutionReportValue;
}

/// <summary>报告里的一个中性字段。</summary>
public sealed record ExecutionReportField(string Key, ExecutionReportValue Value);

/// <summary>一次执行报告的解码结果。</summary>
public sealed record ExecutionReportData(
    ExecutorIdentity Executor,
    string Kind,
    ExecutionReportPhase Phase,
    IReadOnlyList<ExecutionReportField> Fields,
    string? Detail);

/// <summary>执行报告的解码结果：成功给出中性数据，失败给出错误。</summary>
public sealed record ExecutionReportView(ExecutionReportData? Data, IReadOnlyList<Error> Errors)
{
    /// <summary>解码成功。</summary>
    public static ExecutionReportView Of(ExecutionReportData data) => new(data, []);

    /// <summary>解码失败。</summary>
    public static ExecutionReportView Failed(IReadOnlyList<Error> errors) => new(null, errors);
}

/// <summary>一次执行的只读形状。</summary>
public sealed record ExecutionSnapshot(
    ExecutionId Id,
    ExecutionRequest Request,
    ExecutionState State,
    string Progress,
    DateTimeOffset CreatedAt,
    DateTimeOffset? StartedAt,
    DateTimeOffset? FinishedAt,
    IReadOnlyList<ExecutionFailure> Failures,
    ExecutionUsage Usage,
    bool HasRestoreData,
    ExecutionOutputState Outputs,
    ExecutionReportView Report,
    ExecutionId? ContinuedFrom)
{
    /// <summary>最终产出，由输出状态与执行请求的输出端口按声明序装配；未成功的执行没有最终产出。</summary>
    public ExecutionOutput? Output =>
        State == ExecutionState.Succeeded
            ? ExecutionOutputRules.Assemble(Request, Outputs.Outputs)
            : null;
}

/// <summary>一次任务记录条目变化。</summary>
public sealed record ProcessRecordChange(
    TaskId Task,
    int Index,
    ProcessRecordEntry Entry,
    string Delta,
    bool Added);

/// <summary>执行侧需要单独说明的推进与问题。</summary>
public sealed record ExecutionNotice(NoticeLevel Level, string Text)
{
    /// <summary>由错误列表构成一条通知，用于装配与校验失败。</summary>
    public static ExecutionNotice From(IEnumerable<Error> errors, string prefix) =>
        new(NoticeLevel.Error, $"{prefix}：{string.Join("；", errors.Select(error => error.Description))}");
}
