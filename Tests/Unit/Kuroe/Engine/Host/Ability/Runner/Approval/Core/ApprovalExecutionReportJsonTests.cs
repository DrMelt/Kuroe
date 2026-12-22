using Kuroe.Kernel.Execution.Contract.Data;
using Xunit;
using Kuroe.Kernel.Execution.Contract.Report;

namespace Kuroe.Host.Ability.Runner.Approval.Tests;

/// <summary>审批执行报告的写侧文本：非 ASCII 字符按原字符保存。</summary>
public sealed class ApprovalExecutionReportJsonTests
{
    [Fact(DisplayName = "报告负载保留非 ASCII 字符")]
    public void ThePayloadKeepsNonAsciiCharacters()
    {
        ExecutionPayload report = ApprovalReportCodec.Encode(new ApprovalExecutionReportPayload(
            ExecutionReportPhase.Succeeded,
            "审阅",
            "确认计划",
            Approved: true,
            OutputPorts: 0,
            Waited: null,
            Detail: null));

        Assert.Contains("确认计划", report.Payload);
        Assert.DoesNotContain("\\u", report.Payload);
    }
}