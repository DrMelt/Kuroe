using Kuroe.Console.Input;
using Xunit;

namespace Kuroe.Console.Tests.Input;

/// <summary>多行缓冲区：终止行提交，非独占行不提交，空内容取消，初值预填且可改写。</summary>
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

    [Fact(DisplayName = "初值预填进缓冲区，直接提交即原样交出")]
    public void An_initial_value_is_prefilled_and_submitted_as_is()
    {
        MultilineBuffer buffer = new("默认目标");

        Assert.Equal("默认目标\n", buffer.Text);
        Assert.Equal("默认目标", buffer.Submit());
    }

    [Fact(DisplayName = "初值可续写，仍按行进入内容")]
    public void An_initial_value_can_be_continued()
    {
        MultilineBuffer buffer = new("第一行");
        buffer.AppendLine("第二行");

        Assert.Equal("第一行\n第二行", buffer.Submit());
    }

    [Fact(DisplayName = "空初值等同没有初值，空内容仍按取消处理")]
    public void An_empty_initial_value_submits_nothing()
    {
        Assert.Null(new MultilineBuffer(string.Empty).Submit());
        Assert.Null(new MultilineBuffer(null).Submit());
    }

    [Fact(DisplayName = "初值里的换行写法归一，末尾换行不计入内容")]
    public void The_initial_value_newlines_are_normalized()
    {
        MultilineBuffer buffer = new("第一行\r\n第二行\n");

        Assert.Equal("第一行\n第二行", buffer.Submit());
    }

    [Fact(DisplayName = "退格取回上一行接着改写，取完即空")]
    public void The_last_line_can_be_taken_back()
    {
        MultilineBuffer buffer = new("第一行");
        buffer.AppendLine("第二行");

        Assert.True(buffer.TryTakeLastLine(out string second));
        Assert.Equal("第二行", second);
        Assert.True(buffer.TryTakeLastLine(out string first));
        Assert.Equal("第一行", first);
        Assert.False(buffer.TryTakeLastLine(out _));
        Assert.Null(buffer.Submit());
    }
}