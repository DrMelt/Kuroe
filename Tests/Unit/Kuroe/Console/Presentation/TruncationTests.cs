using Kuroe.Console.Presentation;
using Xunit;

namespace Kuroe.Console.Tests.Presentation;

/// <summary>截断按文本元素计算，不拆开代理对与组合字符；截断时追加统一标注。</summary>
public sealed class TruncationTests
{
    [Fact(DisplayName = "截断不拆开代理对")]
    public void Cutting_keeps_surrogate_pairs_together()
    {
        (string text, bool truncated) = Truncation.Cut("😀😀", 1);

        Assert.Equal("😀", text);
        Assert.True(truncated);
    }

    [Fact(DisplayName = "未超过上限时原样返回且不标截断")]
    public void Short_text_is_not_marked()
    {
        Assert.Equal(("甲乙", false), Truncation.Cut("甲乙", 2));
        Assert.Equal("甲乙", Truncation.Marked("甲乙", 2));
    }

    [Fact(DisplayName = "超过上限时追加截断标注")]
    public void Long_text_is_marked()
    {
        Assert.Equal($"甲{Truncation.Mark}", Truncation.Marked("甲乙", 1));
    }
}