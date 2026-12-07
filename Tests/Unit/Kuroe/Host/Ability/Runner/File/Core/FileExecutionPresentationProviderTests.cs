using ErrorOr;
using Kuroe.Kernel.Execution.Shared.Report;
using Kuroe.Kernel.Presentation.Shared;
using Kuroe.TestSupport;
using Xunit;

namespace Kuroe.Host.Ability.Runner.File.Tests;

/// <summary>文件读写表现提供者：按快照上的执行器身份解码各自格式的报告，报告缺失或不可读时报出格式错误。</summary>
public sealed class FileExecutionPresentationProviderTests
{
    private static readonly FileReadExecutionPresentationProvider Reader = new();
    private static readonly FileWriteExecutionPresentationProvider Writer = new();

    [Fact(DisplayName = "读取与写入各认领自己的执行器身份")]
    public void Each_provider_owns_its_own_executor_identity()
    {
        Assert.Equal(FileExecutionReports.ReadExecutor, Reader.Executor);
        Assert.Equal(FileExecutionReports.WriteExecutor, Writer.Executor);
        Assert.NotEqual(Reader.Executor, Writer.Executor);
    }

    [Fact(DisplayName = "读取报告解出路径、字节、字符与截断")]
    public void The_read_section_carries_the_report_fields()
    {
        FlowPresentationSection section = Read(new FileExecutionReportPayload(
            ExecutionReportPhase.Succeeded,
            "读取",
            "{root}/in.txt",
            Bytes: 12,
            Chars: 6,
            Truncated: true,
            Rejection: null,
            Detail: null));

        Assert.Equal("文件读取", section.Title);
        Assert.Equal("成功", Field(section, "阶段"));
        Assert.Equal("{root}/in.txt", Field(section, "路径"));
        Assert.Equal("12", Field(section, "字节"));
        Assert.Equal("6", Field(section, "字符"));
        Assert.Equal("是", Field(section, "已截断"));
        Assert.DoesNotContain(section.Elements, element => element is FlowSectionElement.Text);
    }

    [Fact(DisplayName = "写入报告解出拒绝原因与失败说明")]
    public void The_write_section_carries_the_rejection_and_the_detail()
    {
        FlowPresentationSection section = Write(new FileExecutionReportPayload(
            ExecutionReportPhase.Failed,
            "写入",
            "{root}/out.txt",
            Bytes: null,
            Chars: 0,
            Truncated: false,
            Rejection: "内容超过上限。",
            Detail: "写入失败。"));

        Assert.Equal("文件写入", section.Title);
        Assert.Equal("失败", Field(section, "阶段"));
        Assert.Equal("内容超过上限。", Field(section, "拒绝原因"));
        Assert.Equal("—", Field(section, "字节"));

        FlowSectionElement.Text detail = Assert.IsType<FlowSectionElement.Text>(section.Elements[^1]);
        Assert.Equal(["写入失败。"], detail.Lines);
        Assert.Equal(FlowTone.Error, detail.Tone);
    }

    [Fact(DisplayName = "读取不接受写入格式的报告")]
    public void The_read_provider_rejects_the_write_format()
    {
        ExecutionReport report = FileReportCodec.EncodeWrite(new FileExecutionReportPayload(
            ExecutionReportPhase.Succeeded,
            "写入",
            "{root}/out.txt",
            Bytes: 1,
            Chars: 1,
            Truncated: false,
            Rejection: null,
            Detail: null));

        ErrorOr<FlowPresentationSection> section =
            Reader.Section(ExecutionSnapshots.With(FileExecutionReports.ReadExecutor, report));

        Assert.True(section.IsError);
        Assert.Equal(PresentationErrorCodes.Report, section.FirstError.Code);
    }

    [Fact(DisplayName = "写入不接受读取格式的报告")]
    public void The_write_provider_rejects_the_read_format()
    {
        ExecutionReport report = FileReportCodec.EncodeRead(new FileExecutionReportPayload(
            ExecutionReportPhase.Succeeded,
            "读取",
            "{root}/in.txt",
            Bytes: 1,
            Chars: 1,
            Truncated: false,
            Rejection: null,
            Detail: null));

        ErrorOr<FlowPresentationSection> section =
            Writer.Section(ExecutionSnapshots.With(FileExecutionReports.WriteExecutor, report));

        Assert.True(section.IsError);
        Assert.Equal(PresentationErrorCodes.Report, section.FirstError.Code);
    }

    [Fact(DisplayName = "报告未记录按格式错误报出")]
    public void An_unrecorded_report_is_a_format_error()
    {
        ErrorOr<FlowPresentationSection> read = Reader.Section(
            ExecutionSnapshots.With(
                FileExecutionReports.ReadExecutor,
                ExecutionReport.NotRecorded(FileExecutionReports.ReadExecutor)));
        ErrorOr<FlowPresentationSection> write = Writer.Section(
            ExecutionSnapshots.With(
                FileExecutionReports.WriteExecutor,
                ExecutionReport.NotRecorded(FileExecutionReports.WriteExecutor)));

        Assert.Equal(PresentationErrorCodes.Report, read.FirstError.Code);
        Assert.Equal(PresentationErrorCodes.Report, write.FirstError.Code);
    }

    [Fact(DisplayName = "负载不可读按格式错误报出")]
    public void An_unreadable_payload_is_a_format_error()
    {
        ErrorOr<FlowPresentationSection> section = Reader.Section(
            ExecutionSnapshots.With(
                FileExecutionReports.ReadExecutor,
                new ExecutionReport(FileExecutionReports.ReadExecutor, FileExecutionReports.ReadFormat, "不是 JSON")));

        Assert.True(section.IsError);
        Assert.Equal(PresentationErrorCodes.Report, section.FirstError.Code);
    }

    private static FlowPresentationSection Read(FileExecutionReportPayload payload) =>
        Decoded(Reader.Section(ExecutionSnapshots.With(
            FileExecutionReports.ReadExecutor,
            FileReportCodec.EncodeRead(payload))));

    private static FlowPresentationSection Write(FileExecutionReportPayload payload) =>
        Decoded(Writer.Section(ExecutionSnapshots.With(
            FileExecutionReports.WriteExecutor,
            FileReportCodec.EncodeWrite(payload))));

    private static FlowPresentationSection Decoded(ErrorOr<FlowPresentationSection> section)
    {
        Assert.False(section.IsError, section.FirstError.Description);

        return section.Value;
    }

    private static string Field(FlowPresentationSection section, string name) =>
        section.Elements
            .OfType<FlowSectionElement.Field>()
            .FirstOrDefault(field => field.Name == name)
            ?.Value
        ?? throw new InvalidOperationException($"表现段没有字段 {name}。");
}