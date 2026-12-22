using Xunit;

namespace Kuroe.Host.Ability.Tool.FileAccess.Contract.Tests;

/// <summary>换行风格：归一、识别与转换。</summary>
public sealed class NewLineStyleTests
{
    [Fact(DisplayName = "归一化把 CRLF 与 CR 替换为 LF")]
    public void NormalizeReplacesCrlfAndCrWithLf()
    {
        Assert.Equal("a\nb\nc", NewLineStyle.Normalize("a\r\nb\rc"));
    }

    [Fact(DisplayName = "没有换行时检测返回 LF")]
    public void DetectReturnsLfWithoutANewline()
    {
        Assert.Equal(NewLineStyle.Lf, NewLineStyle.Detect("abc"));
    }

    [Fact(DisplayName = "检测返回第一个换行风格")]
    public void DetectReturnsTheFirstNewlineStyle()
    {
        Assert.Equal(NewLineStyle.CrLf, NewLineStyle.Detect("a\r\nb\nc"));
        Assert.Equal(NewLineStyle.Cr, NewLineStyle.Detect("a\rb\nc"));
        Assert.Equal(NewLineStyle.Lf, NewLineStyle.Detect("a\nb\r\nc"));
    }

    [Fact(DisplayName = "转换把 LF 替换为目标风格")]
    public void ConvertReplacesLfWithTheStyle()
    {
        Assert.Equal("a\r\nb\r\n", NewLineStyle.CrLf.Convert("a\nb\n"));
        Assert.Equal("a\rb\r", NewLineStyle.Cr.Convert("a\nb\n"));
    }

    [Fact(DisplayName = "目标为 LF 时转换保持文本")]
    public void ConvertKeepsTheTextForLf()
    {
        Assert.Equal("a\nb\n", NewLineStyle.Lf.Convert("a\nb\n"));
    }
}