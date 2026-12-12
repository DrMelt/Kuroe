using Kuroe.Kernel.Execution.Shared.Report;
using Xunit;

namespace Kuroe.Host.Ability.Runner.Llm.Tests;

/// <summary>Llm 执行报告的写侧文本：非 ASCII 字符按原字符保存。</summary>
public sealed class LlmExecutionReportJsonTests
{
    [Fact(DisplayName = "报告负载保留非 ASCII 字符")]
    public void The_payload_keeps_non_ascii_characters()
    {
        ExecutionReport report = LlmExecutionReportCodec.Encode(new LlmExecutionReportPayload(
            ExecutionReportPhase.Succeeded,
            "模型",
            Tools: 0,
            HasSystemPrompt: true,
            Requests: 1,
            InputTokens: null,
            OutputTokens: null,
            ContextTokens: null,
            ContractPorts: ["结论"],
            OutstandingPorts: [],
            Resumable: false,
            Detail: null));

        Assert.Contains("结论", report.Payload);
        Assert.DoesNotContain("\\u", report.Payload);
    }
}