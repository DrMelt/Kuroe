using Kuroe.Console.Notification;
using Kuroe.Presentation.Contract;
using Kuroe.Presentation;
using Kuroe.Application.Contract;
using Xunit;

namespace Kuroe.Console.Tests.Notification;

/// <summary>通知投递：占用期间只入队，按到达顺序逐行取出，离开页面后冲刷完毕。</summary>
public sealed class NoticeQueueTests
{
    [Fact(DisplayName = "入队不上屏")]
    public void EnqueueDoesNotWrite()
    {
        RecordingOutput output = new();
        NoticeQueue queue = new(output);

        queue.Enqueue(new Notice("第一条", Tone.Hint));
        queue.Enqueue(new Notice("第二条", Tone.Error));

        Assert.Equal(2, queue.Pending);
        Assert.Empty(output.Lines);
    }

    [Fact(DisplayName = "按到达顺序逐行取出")]
    public void FlushOneTakesOneLineInArrivalOrder()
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
    public void FlushDrainsEveryQueuedNotice()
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
    public void FlushOneOnEmptyQueueWritesNothing()
    {
        RecordingOutput output = new();
        NoticeQueue queue = new(output);

        Assert.False(queue.FlushOne());
        Assert.Empty(output.Lines);
    }

    [Fact(DisplayName = "轮次通知先入队，界面空闲时逐行冲刷")]
    public void ArrivalsAreQueuedAndFlushedOneLinePerRound()
    {
        RecordingOutput output = new();
        NoticeQueue notices = new(output);
        (string text, Tone tone) = AssistantResults.TurnNotice(new DialogueTurnArrival(new TaskId(1), []));
        notices.Enqueue(new Notice(text, tone));

        Assert.Empty(output.Lines);
        Assert.Equal(1, notices.Pending);

        Assert.True(notices.FlushOne());
        Assert.Equal([(text, tone)], output.Lines);
        Assert.Equal(0, notices.Pending);
    }
}
