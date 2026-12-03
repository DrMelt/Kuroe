using Kuroe.ConsoleTui.Notices;
using Kuroe.ConsoleTui.Ports;
using Kuroe.ConsoleTui.Presentation;
using Xunit;

namespace Kuroe.ConsoleTui.Tests;

/// <summary>通知的界面线程入口：后台只交出投递动作，入队发生在界面线程，界面占用期间先排队。</summary>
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
        Assert.Equal(1, queue.Pending);
        Assert.Empty(output.Lines);
    }

    [Fact(DisplayName = "界面线程投递后仍按到达顺序入队")]
    public void Notices_keep_arrival_order_after_dispatch()
    {
        RecordingOutput output = new();
        NoticeQueue queue = new(output);
        QueuedDispatcher dispatcher = new();
        NoticeInbox inbox = new(dispatcher, queue);

        inbox.Post(new Notice("第一条", Tone.Hint));
        inbox.Post(new Notice("第二条", Tone.Error));
        dispatcher.RunPending();
        queue.Flush();

        Assert.Equal(["第一条", "第二条"], output.Lines.Select(line => line.Text));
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