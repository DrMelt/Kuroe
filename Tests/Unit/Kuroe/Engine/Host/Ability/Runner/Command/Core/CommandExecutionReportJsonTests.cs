using Kuroe.Kernel.Execution.Contract.Data;
using Xunit;
using Kuroe.Kernel.Execution.Contract.Report;

namespace Kuroe.Host.Ability.Runner.Command.Tests;

/// <summary>命令执行报告的写侧文本：非 ASCII 字符按原字符保存。</summary>
public sealed class CommandExecutionReportJsonTests
{
    [Fact(DisplayName = "报告负载保留非 ASCII 字符")]
    public void ThePayloadKeepsNonAsciiCharacters()
    {
        ExecutionPayload report = CommandReportCodec.Encode(new CommandExecutionReportPayload(
            ExecutionReportPhase.Succeeded,
            "命令",
            ["参数"],
            WorkingDirectory: null,
            TimeoutSeconds: 1,
            TimedOut: false,
            ExitCode: 0,
            Elapsed: null,
            OutputChars: 0,
            Detail: "命令失败"));

        Assert.Contains("命令失败", report.Payload);
        Assert.DoesNotContain("\\u", report.Payload);
    }
}