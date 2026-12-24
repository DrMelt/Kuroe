using Kuroe.Kernel.Execution.Contract.Record;
using Kuroe.Kernel.Presentation.Contract;
using Xunit;
using App = Kuroe.Application.Contract;

namespace Kuroe.Application.Tests;

/// <summary>代码接口里重复声明的记录格式与展示端口名与内核保持一致，避免两侧各自漂移。</summary>
public sealed class ContractConstantsMirrorTests
{
    [Fact(DisplayName = "过程记录普通文本格式与内核一致")]
    public void PlainProcessRecordFormatMatchesKernel()
    {
        App.ProcessRecordEntry entry = new(
            DateTimeOffset.UnixEpoch,
            App.ProcessRecordLevel.Information,
            "标签",
            "文本");

        Assert.Equal(ProcessRecordFormats.Plain, entry.Format);
    }

    [Fact(DisplayName = "文本产出展示端口名与内核一致")]
    public void ContentPortNameMatchesKernel() =>
        Assert.Equal(FlowExecutionOutputs.ContentPort, App.ExecutionOutputPorts.Content);
}
