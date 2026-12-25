using Kuroe.Kernel.Execution.Contract.Record;
using Xunit;
using App = Kuroe.Application.Model;

namespace Kuroe.Application.Tests;

/// <summary>代码接口里重复声明的记录格式与内核保持一致，避免两侧各自漂移。</summary>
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
}
