using Kuroe.Console.Ports;

namespace Kuroe.Console.Notices;

/// <summary>通知的界面线程入口：后台侧只把投递动作交给投递端口，入队与冲刷发生在界面线程，
/// 通知到达即可显示，不等待下一次页面动作。任何时刻都不直接写屏幕。</summary>
/// <param name="dispatcher">界面线程投递端口。</param>
/// <param name="queue">通知队列。</param>
internal sealed class NoticeInbox(IUiDispatcher dispatcher, NoticeQueue queue)
{
    /// <summary>把一个通知交给界面线程并立即冲刷。</summary>
    public void Post(Notice notice) => dispatcher.Post(() =>
    {
        queue.Enqueue(notice);
        queue.Flush();
    });
}