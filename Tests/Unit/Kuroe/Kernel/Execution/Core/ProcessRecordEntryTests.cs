using Kuroe.Kernel.Execution.Shared.Records;
using Xunit;

namespace Kuroe.Kernel.Execution.Tests;

/// <summary>过程记录条目的建立约束：空标签与空文本被拒绝，空白文本保留。</summary>
public sealed class ProcessRecordEntryTests
{
    private static readonly DateTimeOffset At = DateTimeOffset.UnixEpoch;

    [Fact(DisplayName = "空文本被拒绝")]
    public void Empty_text_is_rejected()
    {
        Assert.Throws<ArgumentException>(() =>
            new ProcessRecordEntry(At, ProcessRecordLevel.Information, "回复", string.Empty));
    }

    [Fact(DisplayName = "空白文本保留为一条记录")]
    public void Whitespace_text_is_kept()
    {
        ProcessRecordEntry entry = new(At, ProcessRecordLevel.Information, "回复", "\n");

        Assert.Equal("\n", entry.Text);
    }

    [Fact(DisplayName = "空标签被拒绝")]
    public void Empty_label_is_rejected()
    {
        Assert.Throws<ArgumentException>(() =>
            new ProcessRecordEntry(At, ProcessRecordLevel.Information, " ", "文本"));
    }
}