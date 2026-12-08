using Kuroe.Console.Notices;
using Kuroe.Console.Ports;
using Kuroe.Console.Presentation;
using Xunit;

namespace Kuroe.Console.Tests.Notices;

/// <summary>通知的界面线程入口：后台只交出投递动作，入队与冲刷发生在界面线程。</summary>
public sealed class NoticeInboxTests
{
    [Fact(DisplayName = "后台通知先交给界面线程，入队发生在界面线程")]
    public void Post_hands_the_action_to_the_dispatcher_before_enqueuing()
    {
        RecordingOutput output = new();
        NoticeQueue queue = new(output);
        QueuedDispatcher dispatcher = new();
        NoticeInbox inbox = new(dispatcher, queue);

        inbox.Post(new Notice("后台结果", Tone.Hint));

        Assert.Equal(1, dispatcher.Pending);
        Assert.Equal(0, queue.Pending);
        Assert.Empty(output.Lines);

        dispatcher.RunPending();

        Assert.Equal(0, dispatcher.Pending);
        Assert.Equal(0, queue.Pending);
        Assert.Equal([("后台结果", Tone.Hint)], output.Lines);
    }

    [Fact(DisplayName = "界面线程投递后按到达顺序立即写出")]
    public void Notices_keep_arrival_order_after_dispatch()
    {
        RecordingOutput output = new();
        NoticeQueue queue = new(output);
        QueuedDispatcher dispatcher = new();
        NoticeInbox inbox = new(dispatcher, queue);

        inbox.Post(new Notice("第一条", Tone.Hint));
        inbox.Post(new Notice("第二条", Tone.Error));
        dispatcher.RunPending();

        Assert.Equal(["第一条", "第二条"], output.Lines.Select(line => line.Text));
    }

    [Fact(DisplayName = "通知冲刷后执行附加动作")]
    public void Post_runs_the_follow_up_after_flushing()
    {
        RecordingOutput output = new();
        NoticeQueue queue = new(output);
        QueuedDispatcher dispatcher = new();
        NoticeInbox inbox = new(dispatcher, queue);
        bool after = false;

        inbox.Post(new Notice("后台结果", Tone.Hint), () => after = true);

        Assert.False(after);
        dispatcher.RunPending();

        Assert.True(after);
        Assert.Equal([("后台结果", Tone.Hint)], output.Lines);
    }

    /// <summary>界面线程投递端口替身：动作先排队，调用 <see cref="RunPending"/> 才执行。</summary>
    private sealed class QueuedDispatcher : IUiDispatcher
    {
        private readonly Queue<Action> _pending = new();

        /// <summary>尚未执行的动作数。</summary>
        public int Pending => _pending.Count;

        /// <inheritdoc/>
        public void Post(Action action) => _pending.Enqueue(action);

        /// <summary>执行已排队的动作，保持到达顺序。</summary>
        public void RunPending()
        {
            while (_pending.TryDequeue(out Action? action))
            {
                action();
            }
        }
    }
}