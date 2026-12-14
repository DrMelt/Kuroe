using Xunit;

namespace Kuroe.Kernel.Presentation.Contract.Tests;

/// <summary>过程记录文本的换行归一与逻辑行切分。</summary>
public sealed class RecordTextTests
{
    [Fact(DisplayName = "归一化把 CRLF 与 CR 转成 LF")]
    public void NormalizeTurnsCrlfAndCrIntoLf()
    {
        Assert.Equal("一\n二\n三", RecordText.Normalize("一\r\n二\r三"));
    }

    [Fact(DisplayName = "行切分处理 CRLF 与 CR 文本")]
    public void LinesSplitsCrlfAndCrText()
    {
        Assert.Equal(["一", "二", "三"], RecordText.Lines("一\r\n二\r三"));
    }

    [Fact(DisplayName = "行切分丢弃末尾终止符")]
    public void LinesDropsTheTrailingTerminator()
    {
        Assert.Equal(["一", "二"], RecordText.Lines("一\n二\n"));
    }

    [Fact(DisplayName = "行切分保留内部空行")]
    public void LinesKeepsInnerEmptyLines()
    {
        Assert.Equal(["一", string.Empty, "二"], RecordText.Lines("一\r\n\r\n二"));
    }

    [Fact(DisplayName = "行切分只丢弃一个末尾空行")]
    public void LinesDropsOnlyOneTrailingEmptyLine()
    {
        Assert.Equal(["一", string.Empty], RecordText.Lines("一\n\n"));
    }

    [Fact(DisplayName = "空文本切分为一个空行")]
    public void LinesOfEmptyTextIsOneEmptyLine()
    {
        Assert.Equal([string.Empty], RecordText.Lines(string.Empty));
    }
}