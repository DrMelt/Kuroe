using Kuroe.Kernel.Execution.Contract.Data;
using Xunit;
using Kuroe.Kernel.Execution.Contract.Report;

namespace Kuroe.Host.Ability.Runner.Input.Tests;

/// <summary>输入执行报告的写侧文本：非 ASCII 字符按原字符保存。</summary>
public sealed class InputExecutionReportJsonTests
{
    [Fact(DisplayName = "报告负载保留非 ASCII 字符")]
    public void ThePayloadKeepsNonAsciiCharacters()
    {
        ExecutionPayload report = InputReportCodec.Encode(new InputExecutionReportPayload(
            ExecutionReportPhase.Succeeded,
            "收话",
            "要做什么",
            Answered: true,
            AnswerChars: 3,
            Waited: null,
            Detail: null));

        Assert.Contains("要做什么", report.Payload);
        Assert.DoesNotContain("\\u", report.Payload);
    }
}