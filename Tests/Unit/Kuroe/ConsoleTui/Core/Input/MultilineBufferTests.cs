using Kuroe.ConsoleTui.Input;
using Xunit;

namespace Kuroe.ConsoleTui.Tests;

/// <summary>多行缓冲区：终止行提交，非独占行不提交，空内容取消。</summary>
public sealed class MultilineBufferTests
{
    [Fact(DisplayName = "终止行单独一行才提交，且不进入内容")]
    public void Terminator_on_its_own_line_submits_without_entering_the_content()
    {
        MultilineBuffer buffer = new();
        buffer.AppendLine("第一行");
        buffer.AppendLine("第二行");

        Assert.True(MultilineBuffer.IsTerminator(MultilineBuffer.Terminator));
        Assert.Equal("第一行\n第二行", buffer.Submit());
    }

    [Fact(DisplayName = "含终止符的行不是独占一行，照常进入内容")]
    public void A_line_that_merely_contains_the_terminator_is_content()
    {
        MultilineBuffer buffer = new();
        buffer.AppendLine(";; 后面还有内容");

        Assert.False(MultilineBuffer.IsTerminator(";; 后面还有内容"));
        Assert.Equal(";; 后面还有内容", buffer.Submit());
    }

    [Fact(DisplayName = "终止行不会被追加到内容")]
    public void Append_of_the_terminator_line_does_not_change_the_content()
    {
        MultilineBuffer buffer = new();
        buffer.AppendLine("第一行");
        buffer.AppendLine(MultilineBuffer.Terminator);

        Assert.Equal("第一行", buffer.Submit());
    }

    [Fact(DisplayName = "空内容提交返回空以表示取消")]
    public void Empty_content_submits_nothing()
    {
        MultilineBuffer buffer = new();

        Assert.Null(buffer.Submit());
    }
}