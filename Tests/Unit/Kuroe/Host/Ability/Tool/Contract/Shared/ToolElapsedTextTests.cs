using Kuroe.Host.Ability.Tool.Contract.Shared.Records;
using Xunit;

namespace Kuroe.Host.Ability.Tool.Contract.Shared.Tests;

/// <summary>工具耗时的交回文本：秒级保留两位小数，极小值给出下限。</summary>
public sealed class ToolElapsedTextTests
{
    [Fact(DisplayName = "秒级耗时保留两位小数")]
    public void Second_elapsed_keeps_two_decimals() =>
        Assert.Equal("执行耗时：0.82 秒", ToolElapsedText.Of(TimeSpan.FromSeconds(0.82)));

    [Fact(DisplayName = "极短耗时给出下限")]
    public void Tiny_elapsed_gives_the_lower_bound() =>
        Assert.Equal("执行耗时：<0.01 秒", ToolElapsedText.Of(TimeSpan.FromSeconds(0.005)));

    [Fact(DisplayName = "整秒耗时保留两位小数")]
    public void Whole_second_elapsed_keeps_two_decimals() =>
        Assert.Equal("执行耗时：2.00 秒", ToolElapsedText.Of(TimeSpan.FromSeconds(2)));

    [Fact(DisplayName = "分钟级耗时仍按秒书写")]
    public void Minute_elapsed_is_written_in_seconds() =>
        Assert.Equal("执行耗时：65.40 秒", ToolElapsedText.Of(TimeSpan.FromSeconds(65.4)));
}