using ErrorOr;
using Kuroe.Kernel.Execution.Contract.Report;
using Kuroe.Kernel.Execution.Contract.Usage;
using Xunit;

namespace Kuroe.Host.Ability.Runner.Llm.Tests.Execution;

/// <summary>Llm 执行报告解码器：按快照上的执行器身份解码报告，报告缺失或不可读时报出格式错误。</summary>
public sealed class LlmExecutionReportDecoderTests
{
    private static readonly LlmExecutionReportDecoder Decoder = new();

    [Fact(DisplayName = "解码器认领 Llm 执行器身份")]
    public void TheDecoderOwnsTheLlmExecutorIdentity() =>
        Assert.Equal(LlmExecutionReports.Executor, Decoder.Executor);

    [Fact(DisplayName = "按报告与用量解出各字段")]
    public void TheSectionCarriesTheReportAndUsageFields()
    {
        LlmExecutionReportPayload payload = new(
            ExecutionReportPhase.Failed,
            "fake",
            Tools: 3,
            HasSystemPrompt: true,
            Requests: 2,
            InputTokens: 30,
            OutputTokens: 8,
            ContextTokens: 12,
            ContractPorts: ["结论", "问题"],
            OutstandingPorts: ["问题"],
            Resumable: true,
            Detail: "模型调用失败。");
        ExecutionUsage usage = new(2, 1, new TokenUsage(30, 8, 38, null, null))
        {
            ContextTokens = 12,
        };

        ExecutionReportData section = Section(payload, usage);

        Assert.Equal("llm", section.Kind);
        Assert.Equal(ExecutionReportPhase.Failed, section.Phase);
        Assert.Equal("fake", Text(section, "model"));
        Assert.Equal(3L, Count(section, "tools"));
        Assert.True(Flag(section, "hasSystemPrompt"));
        Requests(section, "requests", 2, 1);
        Tokens(section, "tokens", 30, 8, 38, null, null);
        Assert.Equal(12L, Context(section, "context"));
        Assert.True(Flag(section, "resumable"));
        Assert.Equal("模型调用失败。", section.Detail);
    }

    [Fact(DisplayName = "没有失败说明时只留字段")]
    public void AnEmptyReportKeepsTheFieldsAlone()
    {
        LlmExecutionReportPayload payload = new(
            ExecutionReportPhase.Started,
            Model: null,
            Tools: 0,
            HasSystemPrompt: false,
            Requests: 0,
            InputTokens: null,
            OutputTokens: null,
            ContextTokens: null,
            ContractPorts: [],
            OutstandingPorts: [],
            Resumable: false,
            Detail: null);

        ExecutionReportData section = Section(payload);

        Assert.Equal(ExecutionReportPhase.Started, section.Phase);
        Assert.Null(Text(section, "model"));
        Requests(section, "requests", 0, 0);
        Tokens(section, "tokens", null, null, null, null, null);
        Assert.Null(Context(section, "context"));
        Assert.Null(section.Detail);
    }

    [Fact(DisplayName = "报告未记录按格式错误报出")]
    public void AnUnrecordedReportIsAFormatError()
    {
        ErrorOr<ExecutionReportData> section = Decoder.Decode(
            ExecutionSnapshots.With(LlmExecutionReports.Executor, ExecutionReport.NotRecorded(LlmExecutionReports.Executor)));

        section.AssertErrorCode(ExecutionReportErrorCodes.Report);
    }

    [Fact(DisplayName = "其它执行器的报告格式按格式错误报出")]
    public void AnotherExecutorReportFormatIsAFormatError()
    {
        ErrorOr<ExecutionReportData> section = Decoder.Decode(
            ExecutionSnapshots.With(
                LlmExecutionReports.Executor,
                new ExecutionReport(LlmExecutionReports.Executor, "other.execution.report.v1", "{}")));

        section.AssertErrorCode(ExecutionReportErrorCodes.Report);
    }

    [Fact(DisplayName = "负载不可读按格式错误报出")]
    public void AnUnreadablePayloadIsAFormatError()
    {
        ErrorOr<ExecutionReportData> section = Decoder.Decode(
            ExecutionSnapshots.With(
                LlmExecutionReports.Executor,
                new ExecutionReport(LlmExecutionReports.Executor, LlmExecutionReports.Format, "不是 JSON")));

        section.AssertErrorCode(ExecutionReportErrorCodes.Report);
    }

    [Fact(DisplayName = "空负载按格式错误报出")]
    public void AnEmptyPayloadIsAFormatError()
    {
        ErrorOr<ExecutionReportData> section = Decoder.Decode(
            ExecutionSnapshots.With(
                LlmExecutionReports.Executor,
                new ExecutionReport(LlmExecutionReports.Executor, LlmExecutionReports.Format, "null")));

        section.AssertErrorCode(ExecutionReportErrorCodes.Report);
    }

    private static ExecutionReportData Section(
        LlmExecutionReportPayload payload,
        ExecutionUsage? usage = null)
    {
        ErrorOr<ExecutionReportData> section = Decoder.Decode(
            ExecutionSnapshots.With(
                LlmExecutionReports.Executor,
                LlmExecutionReportCodec.Encode(payload),
                usage));

        Assert.False(section.IsError, section.FirstError.Description);

        return section.Value;
    }

    private static string? Text(ExecutionReportData section, string key) =>
        section.Fields.FirstOrDefault(field => field.Key == key)?.Value is ExecutionReportValue.Text text
            ? text.Value
            : null;

    private static bool Flag(ExecutionReportData section, string key) =>
        section.Fields.FirstOrDefault(field => field.Key == key)?.Value is ExecutionReportValue.Flag flag
        && flag.Value;

    private static long? Count(ExecutionReportData section, string key) =>
        section.Fields.FirstOrDefault(field => field.Key == key)?.Value is ExecutionReportValue.Count count
            ? count.Value
            : null;

    private static long? Context(ExecutionReportData section, string key) =>
        section.Fields.FirstOrDefault(field => field.Key == key)?.Value is ExecutionReportValue.Context context
            ? context.Value
            : null;

    private static void Requests(ExecutionReportData section, string key, int total, int withoutUsage)
    {
        ExecutionReportValue.Requests requests = Assert.IsType<ExecutionReportValue.Requests>(
            section.Fields.Single(field => field.Key == key).Value);
        Assert.Equal((total, withoutUsage), (requests.Total, requests.WithoutUsage));
    }

    private static void Tokens(
        ExecutionReportData section,
        string key,
        long? input,
        long? output,
        long? total,
        long? cachedInput,
        long? reasoning)
    {
        ExecutionReportValue.Tokens tokens = Assert.IsType<ExecutionReportValue.Tokens>(
            section.Fields.Single(field => field.Key == key).Value);
        Assert.Equal(
            (input, output, total, cachedInput, reasoning),
            (tokens.Input, tokens.Output, tokens.Total, tokens.CachedInput, tokens.Reasoning));
    }
}
