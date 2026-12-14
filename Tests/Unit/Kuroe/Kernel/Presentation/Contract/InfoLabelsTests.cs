using Xunit;
using Kuroe.Kernel.Execution.Contract.Usage;

namespace Kuroe.Kernel.Presentation.Contract.Tests;

/// <summary>token 用量条目与请求次数的展示文本。</summary>
public sealed class InfoLabelsTests
{
    [Fact(DisplayName = "用量条目按输入输出及其子集分组")]
    public void TokenEntriesGroupInputAndOutputWithTheirSubsets()
    {
        ExecutionUsage usage = new(1, 0, new TokenUsage(100, 20, 120, 80, 5));

        Assert.Equal(
            [
                ("输入", "100（83%），缓存输入 80（占输入 80%）"),
                ("输出", "20（17%），推理 5（占输出 25%）"),
                ("合计", "120"),
            ],
            InfoLabels.TokenEntries(usage));
    }

    [Fact(DisplayName = "用量条目省略缺失的子集")]
    public void TokenEntriesOmitSubsetsThatAreMissing()
    {
        ExecutionUsage usage = new(1, 0, new TokenUsage(100, 20, 120, null, null));

        Assert.Equal(
            [
                ("输入", "100（83%）"),
                ("输出", "20（17%）"),
                ("合计", "120"),
            ],
            InfoLabels.TokenEntries(usage));
    }

    [Fact(DisplayName = "一侧未知时省略总量占比")]
    public void TokenEntriesOmitTotalSharesWhenOneSideIsUnknown()
    {
        ExecutionUsage usage = new(1, 0, new TokenUsage(100, null, 100, null, null));

        Assert.Equal(
            [
                ("输入", "100"),
                ("输出", "—"),
                ("合计", "100"),
            ],
            InfoLabels.TokenEntries(usage));
    }

    [Fact(DisplayName = "父项未知时保留子集")]
    public void TokenEntriesKeepASubsetWhenItsParentIsUnknown()
    {
        ExecutionUsage usage = new(1, 0, new TokenUsage(null, 20, 20, 80, null));

        Assert.Equal(
            [
                ("输入", "—，缓存输入 80"),
                ("输出", "20"),
                ("合计", "20"),
            ],
            InfoLabels.TokenEntries(usage));
    }

    [Fact(DisplayName = "四舍五入后总量占比保持一百")]
    public void TokenEntriesKeepTheTotalSharesAtOneHundredAfterRounding()
    {
        ExecutionUsage usage = new(1, 0, new TokenUsage(1, 7, 8, null, null));

        Assert.Equal(
            [
                ("输入", "1（13%）"),
                ("输出", "7（87%）"),
                ("合计", "8"),
            ],
            InfoLabels.TokenEntries(usage));
    }

    [Fact(DisplayName = "基数为零时省略占比")]
    public void TokenEntriesOmitSharesOnAZeroBase()
    {
        ExecutionUsage usage = new(1, 0, new TokenUsage(0, 0, 0, 0, 0));

        Assert.Equal(
            [
                ("输入", "0，缓存输入 0"),
                ("输出", "0，推理 0"),
                ("合计", "0"),
            ],
            InfoLabels.TokenEntries(usage));
    }

    [Fact(DisplayName = "子集超过父项时省略子集占比")]
    public void TokenEntriesOmitSubsetShareWhenTheSubsetExceedsItsParent()
    {
        ExecutionUsage usage = new(1, 0, new TokenUsage(100, 20, 120, 120, 30));

        Assert.Equal(
            [
                ("输入", "100（83%），缓存输入 120"),
                ("输出", "20（17%），推理 30"),
                ("合计", "120"),
            ],
            InfoLabels.TokenEntries(usage));
    }

    [Fact(DisplayName = "没有已知计数时报告缺失")]
    public void TokenEntriesReportMissingWhenNoCountsAreKnown()
    {
        ExecutionUsage usage = new(1, 0, new TokenUsage(null, null, null, 80, 5));

        Assert.Equal(
            [("用量", "未提供")],
            InfoLabels.TokenEntries(usage));
    }

    [Fact(DisplayName = "请求追加没有用量的请求次数")]
    public void RequestsAppendTheCountOfRequestsWithoutUsage()
    {
        Assert.Equal("0 次", InfoLabels.Requests(ExecutionUsage.None));
        Assert.Equal("2 次（1 次未返回用量）", InfoLabels.Requests(new ExecutionUsage(2, 1, TokenUsage.None)));
        Assert.Equal("2 次（均未返回用量）", InfoLabels.Requests(new ExecutionUsage(2, 2, TokenUsage.None)));
    }
}