using Kuroe.ConsoleTui.Ports;

namespace Kuroe.ConsoleTui.Notices;

/// <summary>通知的界面线程入口：后台侧只把投递动作交给投递端口，入队发生在界面线程，
/// 界面占用期间动作排队，等界面空闲再入队，任何时刻都不直接写屏幕。</summary>
/// <param name="dispatcher">界面线程投递端口。</param>
/// <param name="queue">通知队列。</param>
internal sealed class NoticeInbox(IUiDispatcher dispatcher, NoticeQueue queue)
{
    /// <summary>把一个通知交给界面线程入队。</summary>
    public void Post(Notice notice) => dispatcher.Post(() => queue.Enqueue(notice));
}