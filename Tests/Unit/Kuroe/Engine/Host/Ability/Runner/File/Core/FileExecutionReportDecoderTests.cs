using ErrorOr;
using Kuroe.Kernel.Execution.Contract.Report;
using Kuroe.TestSupport;
using Xunit;

namespace Kuroe.Host.Ability.Runner.File.Tests;

/// <summary>文件读写执行报告解码器：按快照上的执行器身份解码各自格式的报告，报告缺失或不可读时报出格式错误。</summary>
public sealed class FileExecutionReportDecoderTests
{
    private static readonly FileReadExecutionReportDecoder Reader = new();
    private static readonly FileWriteExecutionReportDecoder Writer = new();

    [Fact(DisplayName = "读取与写入各认领自己的执行器身份")]
    public void EachDecoderOwnsItsOwnExecutorIdentity()
    {
        Assert.Equal(FileExecutionReports.ReadExecutor, Reader.Executor);
        Assert.Equal(FileExecutionReports.WriteExecutor, Writer.Executor);
        Assert.NotEqual(Reader.Executor, Writer.Executor);
    }

    [Fact(DisplayName = "读取报告解出路径、字节、字符与截断")]
    public void TheReadSectionCarriesTheReportFields()
    {
        ExecutionReportData section = Read(new FileExecutionReportPayload(
            ExecutionReportPhase.Succeeded,
            "读取",
            "{root}/in.txt",
            Bytes: 12,
            Chars: 6,
            Truncated: true,
            Rejection: null,
            Detail: null));

        Assert.Equal("file.read", section.Kind);
        Assert.Equal(ExecutionReportPhase.Succeeded, section.Phase);
        Assert.Equal("{root}/in.txt", Text(section, "path"));
        Assert.Equal(12L, Count(section, "bytes"));
        Assert.Equal(6L, Count(section, "chars"));
        Assert.True(Flag(section, "truncated"));
        Assert.Null(section.Detail);
    }

    [Fact(DisplayName = "写入报告解出拒绝原因与失败说明")]
    public void TheWriteSectionCarriesTheRejectionAndTheDetail()
    {
        ExecutionReportData section = Write(new FileExecutionReportPayload(
            ExecutionReportPhase.Failed,
            "写入",
            "{root}/out.txt",
            Bytes: null,
            Chars: 0,
            Truncated: false,
            Rejection: "内容超过上限。",
            Detail: "写入失败。"));

        Assert.Equal("file.write", section.Kind);
        Assert.Equal(ExecutionReportPhase.Failed, section.Phase);
        Assert.Equal("内容超过上限。", Text(section, "rejection"));
        Assert.Null(Count(section, "bytes"));
        Assert.Equal("写入失败。", section.Detail);


    }

    [Fact(DisplayName = "读取不接受写入格式的报告")]
    public void TheReadDecoderRejectsTheWriteFormat()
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

        ErrorOr<ExecutionReportData> section =
            Reader.Decode(ExecutionSnapshots.With(FileExecutionReports.ReadExecutor, report));

        section.AssertErrorCode(ExecutionReportErrorCodes.Report);
    }

    [Fact(DisplayName = "写入不接受读取格式的报告")]
    public void TheWriteDecoderRejectsTheReadFormat()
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

        ErrorOr<ExecutionReportData> section =
            Writer.Decode(ExecutionSnapshots.With(FileExecutionReports.WriteExecutor, report));

        section.AssertErrorCode(ExecutionReportErrorCodes.Report);
    }

    [Fact(DisplayName = "报告未记录按格式错误报出")]
    public void AnUnrecordedReportIsAFormatError()
    {
        ErrorOr<ExecutionReportData> read = Reader.Decode(
            ExecutionSnapshots.With(
                FileExecutionReports.ReadExecutor,
                ExecutionReport.NotRecorded(FileExecutionReports.ReadExecutor)));
        ErrorOr<ExecutionReportData> write = Writer.Decode(
            ExecutionSnapshots.With(
                FileExecutionReports.WriteExecutor,
                ExecutionReport.NotRecorded(FileExecutionReports.WriteExecutor)));

        Assert.Equal(ExecutionReportErrorCodes.Report, read.FirstError.Code);
        Assert.Equal(ExecutionReportErrorCodes.Report, write.FirstError.Code);
    }

    [Fact(DisplayName = "负载不可读按格式错误报出")]
    public void AnUnreadablePayloadIsAFormatError()
    {
        ErrorOr<ExecutionReportData> section = Reader.Decode(
            ExecutionSnapshots.With(
                FileExecutionReports.ReadExecutor,
                new ExecutionReport(FileExecutionReports.ReadExecutor, FileExecutionReports.ReadFormat, "不是 JSON")));

        section.AssertErrorCode(ExecutionReportErrorCodes.Report);
    }

    private static ExecutionReportData Read(FileExecutionReportPayload payload) =>
        Decoded(Reader.Decode(ExecutionSnapshots.With(
            FileExecutionReports.ReadExecutor,
            FileReportCodec.EncodeRead(payload))));

    private static ExecutionReportData Write(FileExecutionReportPayload payload) =>
        Decoded(Writer.Decode(ExecutionSnapshots.With(
            FileExecutionReports.WriteExecutor,
            FileReportCodec.EncodeWrite(payload))));

    private static ExecutionReportData Decoded(ErrorOr<ExecutionReportData> section)
    {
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
}
