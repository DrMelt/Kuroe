using Kuroe.ConsoleTui.Notices;
using Kuroe.ConsoleTui.Presentation;
using Xunit;

namespace Kuroe.ConsoleTui.Tests;

/// <summary>通知投递：占用期间只入队，按到达顺序逐行取出，离开页面后冲刷完毕。</summary>
public sealed class NoticeQueueTests
{
    [Fact(DisplayName = "入队不上屏")]
    public void Enqueue_does_not_write()
    {
        RecordingOutput output = new();
        NoticeQueue queue = new(output);

        queue.Enqueue(new Notice("第一条", Tone.Hint));
        queue.Enqueue(new Notice("第二条", Tone.Error));

        Assert.Equal(2, queue.Pending);
        Assert.Empty(output.Lines);
    }

    [Fact(DisplayName = "按到达顺序逐行取出")]
    public void FlushOne_takes_one_line_in_arrival_order()
    {
        RecordingOutput output = new();
        NoticeQueue queue = new(output);
        queue.Enqueue(new Notice("第一条", Tone.Hint));
        queue.Enqueue(new Notice("第二条", Tone.Error));

        Assert.True(queue.FlushOne());

        Assert.Equal([("第一条", Tone.Hint)], output.Lines);
        Assert.Equal(1, queue.Pending);
    }

    [Fact(DisplayName = "离开页面后冲刷完毕且不再多于一次写入")]
    public void Flush_drains_every_queued_notice()
    {
        RecordingOutput output = new();
        NoticeQueue queue = new(output);
        queue.Enqueue(new Notice("第一条", Tone.Hint));
        queue.Enqueue(new Notice("第二条", Tone.Warning));
        queue.Enqueue(new Notice("第三条", Tone.Error));

        queue.Flush();

        Assert.Equal(0, queue.Pending);
        Assert.Equal(
            ["第一条", "第二条", "第三条"],
            output.Lines.Select(line => line.Text));
    }

    [Fact(DisplayName = "队列为空时取出返回假且不写出")]
    public void FlushOne_on_empty_queue_writes_nothing()
    {
        RecordingOutput output = new();
        NoticeQueue queue = new(output);

        Assert.False(queue.FlushOne());
        Assert.Empty(output.Lines);
    }
}