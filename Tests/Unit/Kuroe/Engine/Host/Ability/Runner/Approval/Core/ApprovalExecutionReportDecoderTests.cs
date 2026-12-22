using ErrorOr;
using Kuroe.Kernel.Execution.Contract.Report;
using Kuroe.TestSupport;
using Xunit;

namespace Kuroe.Host.Ability.Runner.Approval.Tests;

/// <summary>审批执行报告解码器：按快照上的执行器身份解码报告，报告缺失或不可读时报出格式错误。</summary>
public sealed class ApprovalExecutionReportDecoderTests
{
    private static readonly ApprovalExecutionReportDecoder Decoder = new();

    [Fact(DisplayName = "解码器认领审批执行器身份")]
    public void TheDecoderOwnsTheApprovalExecutorIdentity() =>
        Assert.Equal(ApprovalExecutionReports.Executor, Decoder.Executor);

    [Fact(DisplayName = "按报告解出各字段")]
    public void TheSectionCarriesTheReportFields()
    {
        ExecutionReportData section = Section(new ApprovalExecutionReportPayload(
            ExecutionReportPhase.Succeeded,
            "批准",
            "是否合并",
            Approved: true,
            OutputPorts: 2,
            Waited: TimeSpan.FromSeconds(4),
            Detail: null));

        Assert.Equal("approval", section.Kind);
        Assert.Equal(ExecutionReportPhase.Succeeded, section.Phase);
        Assert.Equal("批准", Text(section, "step"));
        Assert.Equal("是否合并", Text(section, "question"));
        Assert.True(Flag(section, "approved"));
        Assert.Equal(2L, Count(section, "outputPorts"));
        Assert.Equal(TimeSpan.FromSeconds(4), Elapsed(section, "waited"));
        Assert.Null(section.Detail);
    }

    [Fact(DisplayName = "失败报告带出文本形式的说明")]
    public void AFailureReportCarriesTheDetailAsText()
    {
        ExecutionReportData section = Section(new ApprovalExecutionReportPayload(
            ExecutionReportPhase.Interrupted,
            "批准",
            Question: null,
            Approved: false,
            OutputPorts: 0,
            Waited: null,
            Detail: "等待被中断。"));

        Assert.Equal(ExecutionReportPhase.Interrupted, section.Phase);
        Assert.Null(Text(section, "question"));
        Assert.False(Flag(section, "approved"));
        Assert.Equal(0L, Count(section, "outputPorts"));
        Assert.Equal("等待被中断。", section.Detail);
    }

    [Fact(DisplayName = "报告未记录按格式错误报出")]
    public void AnUnrecordedReportIsAFormatError()
    {
        ErrorOr<ExecutionReportData> section = Decoder.Decode(
            ExecutionSnapshots.With(
                ApprovalExecutionReports.Executor,
                ExecutionReport.NotRecorded(ApprovalExecutionReports.Executor)));

        section.AssertErrorCode(ExecutionReportErrorCodes.Report);
    }

    [Fact(DisplayName = "其它执行器的报告格式按格式错误报出")]
    public void AnotherExecutorReportFormatIsAFormatError()
    {
        ErrorOr<ExecutionReportData> section = Decoder.Decode(
            ExecutionSnapshots.With(
                ApprovalExecutionReports.Executor,
                new ExecutionReport(ApprovalExecutionReports.Executor, "other.execution.report.v1", "{}")));

        section.AssertErrorCode(ExecutionReportErrorCodes.Report);
    }

    [Fact(DisplayName = "负载不可读按格式错误报出")]
    public void AnUnreadablePayloadIsAFormatError()
    {
        ErrorOr<ExecutionReportData> section = Decoder.Decode(
            ExecutionSnapshots.With(
                ApprovalExecutionReports.Executor,
                new ExecutionReport(ApprovalExecutionReports.Executor, ApprovalExecutionReports.Format, "不是 JSON")));

        section.AssertErrorCode(ExecutionReportErrorCodes.Report);
    }

    private static ExecutionReportData Section(ApprovalExecutionReportPayload payload)
    {
        ErrorOr<ExecutionReportData> section = Decoder.Decode(
            ExecutionSnapshots.With(ApprovalExecutionReports.Executor, ApprovalReportCodec.Encode(payload)));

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
