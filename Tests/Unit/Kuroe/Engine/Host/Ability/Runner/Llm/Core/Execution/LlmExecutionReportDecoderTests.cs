using ErrorOr;
using Kuroe.Host.Ability.Runner.Llm.Usage;
using Kuroe.Kernel.Execution.Contract.Data;
using Kuroe.Kernel.Execution.Contract.Report;
using Xunit;

namespace Kuroe.Host.Ability.Runner.Llm.Tests.Execution;

/// <summary>Llm 执行报告解码器：按快照上的执行器身份解码报告与用量，报告或用量缺失或不可读时报出错误。</summary>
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

    [Fact(DisplayName = "缺少报告载荷按格式错误报出")]
    public void AMissingReportIsAFormatError()
    {
        ErrorOr<ExecutionReportData> section = Decoder.Decode(
            ExecutionSnapshots.With(
                LlmExecutionReports.Executor,
                ExecutionData.Of(LlmExecutionDataCodec.Encode(ExecutionUsage.None))));

        section.AssertErrorCode(ExecutionReportErrorCodes.Report);
    }

    [Fact(DisplayName = "其它执行器的报告格式按格式错误报出")]
    public void AnotherExecutorReportFormatIsAFormatError()
    {
        ErrorOr<ExecutionReportData> section = Decoder.Decode(
            ExecutionSnapshots.With(
                LlmExecutionReports.Executor,
                ExecutionData.Of(
                    LlmExecutionDataCodec.Encode(ExecutionUsage.None),
                    new ExecutionPayload("other.execution.report.v1", "{}"))));

        section.AssertErrorCode(ExecutionReportErrorCodes.Report);
    }

    [Fact(DisplayName = "负载不可读按格式错误报出")]
    public void AnUnreadablePayloadIsAFormatError()
    {
        ErrorOr<ExecutionReportData> section = Decoder.Decode(
            ExecutionSnapshots.With(
                LlmExecutionReports.Executor,
                ExecutionData.Of(
                    LlmExecutionDataCodec.Encode(ExecutionUsage.None),
                    new ExecutionPayload(LlmExecutionReports.Format, "不是 JSON"))));

        section.AssertErrorCode(ExecutionReportErrorCodes.Report);
    }

    [Fact(DisplayName = "空负载按格式错误报出")]
    public void AnEmptyPayloadIsAFormatError()
    {
        ErrorOr<ExecutionReportData> section = Decoder.Decode(
            ExecutionSnapshots.With(
                LlmExecutionReports.Executor,
                ExecutionData.Of(
                    LlmExecutionDataCodec.Encode(ExecutionUsage.None),
                    new ExecutionPayload(LlmExecutionReports.Format, "null"))));

        section.AssertErrorCode(ExecutionReportErrorCodes.Report);
    }

    [Fact(DisplayName = "缺少用量执行数据按数据错误报出")]
    public void AMissingUsageDataIsADataError()
    {
        ErrorOr<ExecutionReportData> section = Decoder.Decode(
            ExecutionSnapshots.With(
                LlmExecutionReports.Executor,
                ExecutionData.Of(LlmExecutionReportCodec.Encode(ReportPayload()))));

        section.AssertErrorCode(ExecutionReportErrorCodes.Data);
    }

    [Fact(DisplayName = "用量执行数据负载不可读按数据错误报出")]
    public void AnUnreadableUsageDataPayloadIsADataError()
    {
        ErrorOr<ExecutionReportData> section = Decoder.Decode(
            ExecutionSnapshots.With(
                LlmExecutionReports.Executor,
                ExecutionData.Of(
                    new ExecutionPayload(LlmExecutionData.Format, "不是 JSON"),
                    LlmExecutionReportCodec.Encode(ReportPayload()))));

        section.AssertErrorCode(ExecutionReportErrorCodes.Data);
    }

    [Fact(DisplayName = "摘要只带请求次数、上下文与 token，没有请求时为空")]
    public void TheSummaryCarriesRequestsContextAndTokens()
    {
        ExecutionUsage usage = new(2, 1, new TokenUsage(30, 8, 38, 4, 2))
        {
            ContextTokens = 12,
        };
        ExecutionSnapshotValue snapshot = Snapshot(usage);

        ErrorOr<ExecutionReportData?> summary = Decoder.Summary(snapshot.Value);

        Assert.False(summary.IsError, summary.FirstError.Description);
        ExecutionReportData data = summary.Value ?? throw new InvalidOperationException("没有摘要。");
        Requests(data, "requests", 2, 1);
        Tokens(data, "tokens", 30, 8, 38, 4, 2);
        Assert.Equal(12L, Context(data, "context"));
    }

    [Fact(DisplayName = "没有模型请求的执行没有摘要")]
    public void AnExecutionWithoutModelRequestsHasNoSummary()
    {
        ErrorOr<ExecutionReportData?> summary = Decoder.Summary(
            Snapshot(ExecutionUsage.None).Value);

        Assert.False(summary.IsError, summary.FirstError.Description);
        Assert.Null(summary.Value);
    }

    private readonly record struct ExecutionSnapshotValue(Kernel.Execution.Contract.State.ExecutionSnapshot Value);

    private static ExecutionSnapshotValue Snapshot(ExecutionUsage usage) =>
        new(ExecutionSnapshots.With(
            LlmExecutionReports.Executor,
            ExecutionData.Of(
                LlmExecutionDataCodec.Encode(usage),
                LlmExecutionReportCodec.Encode(ReportPayload()))));

    private static LlmExecutionReportPayload ReportPayload() => new(
        ExecutionReportPhase.Started,
        Model: null,
        Tools: 0,
        HasSystemPrompt: false,
        ContractPorts: [],
        OutstandingPorts: [],
        Resumable: false,
        Detail: null);

    private static ExecutionReportData Section(
        LlmExecutionReportPayload payload,
        ExecutionUsage? usage = null)
    {
        ErrorOr<ExecutionReportData> section = Decoder.Decode(
            ExecutionSnapshots.With(
                LlmExecutionReports.Executor,
                ExecutionData.Of(
                    LlmExecutionDataCodec.Encode(usage ?? ExecutionUsage.None),
                    LlmExecutionReportCodec.Encode(payload))));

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
