using Kuroe.Kernel.Execution.Shared.Report;
using Xunit;

namespace Kuroe.Host.Ability.Runner.File.Tests;

/// <summary>文件执行报告的写侧文本：非 ASCII 字符按原字符保存。</summary>
public sealed class FileExecutionReportJsonTests
{
    [Fact(DisplayName = "读取与写入报告负载保留非 ASCII 字符")]
    public void Both_payloads_keep_non_ascii_characters()
    {
        FileExecutionReportPayload payload = new(
            ExecutionReportPhase.Failed,
            "写入",
            "路径",
            Bytes: null,
            Chars: 0,
            Truncated: false,
            Rejection: "内容超过上限。",
            Detail: "写入失败。");

        ExecutionReport read = FileReportCodec.EncodeRead(payload);
        ExecutionReport write = FileReportCodec.EncodeWrite(payload);

        Assert.Contains("路径", read.Payload);
        Assert.DoesNotContain("\\u", read.Payload);
        Assert.Contains("写入失败。", write.Payload);
        Assert.DoesNotContain("\\u", write.Payload);
    }
}