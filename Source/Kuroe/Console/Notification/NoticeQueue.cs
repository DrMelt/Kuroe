using Kuroe.Console.Presentation;
using Kuroe.Console.PortContract;

namespace Kuroe.Console.Notification;

/// <summary>通知的一条：文案与色调。</summary>
/// <param name="Text">通知文案。</param>
/// <param name="Tone">呈现色调。</param>
internal sealed record Notice(string Text, Tone Tone);

/// <summary>通知的排队与冲刷：按到达顺序入队与取出，调用方决定何时冲刷。</summary>
/// <param name="output">上屏出口，通知只经它写出。</param>
internal sealed class NoticeQueue(IOutputPort output)
{
    private readonly Queue<Notice> _pending = new();
    private readonly Lock _gate = new();

    /// <summary>等待冲刷的条数。</summary>
    public int Pending
    {
        get
        {
            lock (_gate)
            {
                return _pending.Count;
            }
        }
    }

    /// <summary>把一条通知放到队尾，不直接上屏。</summary>
    public void Enqueue(Notice notice)
    {
        lock (_gate)
        {
            _pending.Enqueue(notice);
        }
    }

    /// <summary>取出下一条并按到达顺序写出，队列为空时返回 false。一次只处理一行。</summary>
    public bool FlushOne()
    {
        Notice notice;
        lock (_gate)
        {
            if (!_pending.TryDequeue(out notice!))
            {
                return false;
            }
        }

        output.Line(notice.Text, notice.Tone);

        return true;
    }

    /// <summary>冲刷全部排队通知，保持到达顺序。</summary>
    public void Flush()
    {
        bool next = true;
        while (next)
        {
            next = FlushOne();
        }
    }
}