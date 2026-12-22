using ErrorOr;
using Kuroe.Kernel.Execution.Contract.Report;
using Kuroe.TestSupport;
using Xunit;

namespace Kuroe.Host.Ability.Runner.Input.Tests;

/// <summary>输入执行报告解码器：按快照上的执行器身份解码报告，报告缺失或不可读时报出格式错误。</summary>
public sealed class InputExecutionReportDecoderTests
{
    private static readonly InputExecutionReportDecoder Decoder = new();

    [Fact(DisplayName = "解码器认领输入执行器身份")]
    public void TheDecoderOwnsTheInputExecutorIdentity() =>
        Assert.Equal(InputExecutionReports.Executor, Decoder.Executor);

    [Fact(DisplayName = "按报告解出各字段")]
    public void TheSectionCarriesTheReportFields()
    {
        ExecutionReportData section = Section(new InputExecutionReportPayload(
            ExecutionReportPhase.Succeeded,
            "收话",
            "要做什么",
            Answered: true,
            AnswerChars: 7,
            Waited: TimeSpan.FromSeconds(3),
            Detail: null));

        Assert.Equal("input", section.Kind);
        Assert.Equal(ExecutionReportPhase.Succeeded, section.Phase);
        Assert.Equal("收话", Text(section, "step"));
        Assert.Equal("要做什么", Text(section, "question"));
        Assert.True(Flag(section, "answered"));
        Assert.Equal(7L, Count(section, "answerChars"));
        Assert.Equal(TimeSpan.FromSeconds(3), Elapsed(section, "waited"));
        Assert.Null(section.Detail);
    }

    [Fact(DisplayName = "失败报告带出文本形式的说明")]
    public void AFailureReportCarriesTheDetailAsText()
    {
        ExecutionReportData section = Section(new InputExecutionReportPayload(
            ExecutionReportPhase.Failed,
            "收话",
            Question: null,
            Answered: false,
            AnswerChars: 0,
            Waited: null,
            Detail: "等待被取消。"));

        Assert.Null(Text(section, "question"));
        Assert.Null(Elapsed(section, "waited"));

        Assert.Equal("等待被取消。", section.Detail);
    }

    [Fact(DisplayName = "报告未记录按格式错误报出")]
    public void AnUnrecordedReportIsAFormatError()
    {
        ErrorOr<ExecutionReportData> section = Decoder.Decode(
            ExecutionSnapshots.With(
                InputExecutionReports.Executor,
                ExecutionReport.NotRecorded(InputExecutionReports.Executor)));

        section.AssertErrorCode(ExecutionReportErrorCodes.Report);
    }

    [Fact(DisplayName = "其它执行器的报告格式按格式错误报出")]
    public void AnotherExecutorReportFormatIsAFormatError()
    {
        ErrorOr<ExecutionReportData> section = Decoder.Decode(
            ExecutionSnapshots.With(
                InputExecutionReports.Executor,
                new ExecutionReport(InputExecutionReports.Executor, "other.execution.report.v1", "{}")));

        section.AssertErrorCode(ExecutionReportErrorCodes.Report);
    }

    [Fact(DisplayName = "负载不可读按格式错误报出")]
    public void AnUnreadablePayloadIsAFormatError()
    {
        ErrorOr<ExecutionReportData> section = Decoder.Decode(
            ExecutionSnapshots.With(
                InputExecutionReports.Executor,
                new ExecutionReport(InputExecutionReports.Executor, InputExecutionReports.Format, "不是 JSON")));

        section.AssertErrorCode(ExecutionReportErrorCodes.Report);
    }

    private static ExecutionReportData Section(InputExecutionReportPayload payload)
    {
        ErrorOr<ExecutionReportData> section = Decoder.Decode(
            ExecutionSnapshots.With(InputExecutionReports.Executor, InputReportCodec.Encode(payload)));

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

    private static TimeSpan? Elapsed(ExecutionReportData section, string key) =>
        section.Fields.FirstOrDefault(field => field.Key == key)?.Value is ExecutionReportValue.Elapsed elapsed
            ? elapsed.Value
            : null;
}
