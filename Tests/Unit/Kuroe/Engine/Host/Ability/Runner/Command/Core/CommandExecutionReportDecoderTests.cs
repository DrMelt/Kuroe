using ErrorOr;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.Report;
using Kuroe.TestSupport;
using Xunit;

namespace Kuroe.Host.Ability.Runner.Command.Tests;

/// <summary>命令执行报告解码器：按快照上的执行器身份解码报告，报告缺失或不可读时报出格式错误。</summary>
public sealed class CommandExecutionReportDecoderTests
{
    private static readonly CommandExecutionReportDecoder Decoder = new();

    [Fact(DisplayName = "解码器认领命令执行器身份")]
    public void TheDecoderOwnsTheCommandExecutorIdentity() =>
        Assert.Equal(CommandExecutionReports.Executor, Decoder.Executor);

    [Fact(DisplayName = "按报告解出各字段")]
    public void TheSectionCarriesTheReportFields()
    {
        CommandExecutionReportPayload payload = new(
            ExecutionReportPhase.Succeeded,
            "dotnet",
            ["--version"],
            @"D:\work",
            TimeoutSeconds: 5,
            TimedOut: false,
            ExitCode: 0,
            Elapsed: TimeSpan.FromSeconds(2),
            OutputChars: 12,
            Detail: null);

        ExecutionReportData section = Section(payload);

        Assert.Equal("command", section.Kind);
        Assert.Equal(ExecutionReportPhase.Succeeded, section.Phase);
        Assert.Equal("dotnet", Text(section, "program"));
        Assert.Equal(["--version"], Texts(section, "arguments"));
        Assert.Equal(@"D:\work", Text(section, "workingDirectory"));
        Assert.Equal(5L, Count(section, "timeoutSeconds"));
        Assert.False(Flag(section, "timedOut"));
        Assert.Equal(0L, Count(section, "exitCode"));
        Assert.Equal(TimeSpan.FromSeconds(2), Elapsed(section, "elapsed"));
        Assert.Equal(12L, Count(section, "outputChars"));
        Assert.Null(section.Detail);
    }

    [Fact(DisplayName = "失败报告带出文本形式的说明")]
    public void AFailureReportCarriesTheDetailAsText()
    {
        CommandExecutionReportPayload payload = new(
            ExecutionReportPhase.Failed,
            "dotnet",
            [],
            WorkingDirectory: null,
            TimeoutSeconds: 5,
            TimedOut: true,
            ExitCode: null,
            Elapsed: null,
            OutputChars: 0,
            Detail: "命令超时。\n已终止。");

        ExecutionReportData section = Section(payload);

        Assert.Equal([], Texts(section, "arguments"));
        Assert.Null(Text(section, "workingDirectory"));
        Assert.Null(Count(section, "exitCode"));
        Assert.Null(Elapsed(section, "elapsed"));
        Assert.Equal("命令超时。\n已终止。", section.Detail);
    }

    [Fact(DisplayName = "报告未记录按格式错误报出")]
    public void AnUnrecordedReportIsAFormatError()
    {
        ErrorOr<ExecutionReportData> section = Decoder.Decode(
            ExecutionSnapshots.With(
                CommandExecutionReports.Executor,
                ExecutionReport.NotRecorded(CommandExecutionReports.Executor)));

        section.AssertErrorCode(ExecutionReportErrorCodes.Report);
    }

    [Fact(DisplayName = "其它执行器的报告格式按格式错误报出")]
    public void AnotherExecutorReportFormatIsAFormatError()
    {
        ErrorOr<ExecutionReportData> section = Decoder.Decode(
            ExecutionSnapshots.With(
                CommandExecutionReports.Executor,
                new ExecutionReport(CommandExecutionReports.Executor, "other.execution.report.v1", "{}")));

        section.AssertErrorCode(ExecutionReportErrorCodes.Report);
    }

    [Fact(DisplayName = "负载不可读按格式错误报出")]
    public void AnUnreadablePayloadIsAFormatError()
    {
        ErrorOr<ExecutionReportData> section = Decoder.Decode(
            ExecutionSnapshots.With(
                CommandExecutionReports.Executor,
                new ExecutionReport(CommandExecutionReports.Executor, CommandExecutionReports.Format, "不是 JSON")));

        section.AssertErrorCode(ExecutionReportErrorCodes.Report);
    }

    [Fact(DisplayName = "报告属于其它执行器时按格式错误报出")]
    public void AReportFromAnotherExecutorIsAFormatError()
    {
        ExecutionReport report = CommandReportCodec.Encode(new CommandExecutionReportPayload(
            ExecutionReportPhase.Succeeded,
            "dotnet",
            [],
            WorkingDirectory: null,
            TimeoutSeconds: 1,
            TimedOut: false,
            ExitCode: 0,
            Elapsed: null,
            OutputChars: 0,
            Detail: null));

        ErrorOr<ExecutionReportData> section = Decoder.Decode(
            ExecutionSnapshots.With(
                CommandExecutionReports.Executor,
                report with { Executor = new ExecutorIdentity("other") }));

        section.AssertErrorCode(ExecutionReportErrorCodes.Report);
    }

    private static ExecutionReportData Section(CommandExecutionReportPayload payload)
    {
        ErrorOr<ExecutionReportData> section = Decoder.Decode(
            ExecutionSnapshots.With(CommandExecutionReports.Executor, CommandReportCodec.Encode(payload)));

        Assert.False(section.IsError, section.FirstError.Description);

        return section.Value;
    }

    private static string? Text(ExecutionReportData section, string key) =>
        section.Fields.FirstOrDefault(field => field.Key == key)?.Value is ExecutionReportValue.Text text
            ? text.Value
            : null;

    private static IReadOnlyList<string> Texts(ExecutionReportData section, string key) =>
        section.Fields.FirstOrDefault(field => field.Key == key)?.Value is ExecutionReportValue.Texts texts
            ? texts.Values
            : [];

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
