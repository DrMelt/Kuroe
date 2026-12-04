using Terminal.Gui.App;
using Kuroe.ConsoleTui.Notices;
using Kuroe.ConsoleTui.Ports;
using Kuroe.ConsoleTui.Presentation;
using Kuroe.ConsoleTui.Views;
using Kuroe.Kernel.Execution.Shared.Notice;

namespace Kuroe.ConsoleTui;

/// <summary>全屏界面的真实实现：由会话构造，建立 Terminal.Gui 实例并初始化，运行页面容器后释放。
/// 会话的后台通知只经界面线程投递端口入队，界面占用期间排队，界面空闲或离开页面时冲刷，不直接写屏幕。
/// 会话交出的五类端口、交互端口与上屏出口一起交给页面容器。</summary>
internal sealed class TerminalGuiShell : ITuiShell
{
    private readonly ITuiSession _session;
    private readonly IApplication _application;
    private readonly NoticeInbox _inbox;
    private readonly PageWindow _root;

    /// <param name="session">会话，交出页面内容来源、五类端口与两类后台通知。</param>
    public TerminalGuiShell(ITuiSession session)
    {
        _session = session;
        _application = Application.Create().Init();
        IUiDispatcher dispatcher = new UiDispatcher(_application);
        OutputView output = new(dispatcher);
        NoticeQueue notices = new(output);
        _inbox = new NoticeInbox(dispatcher, notices);
        _root = new PageWindow(
            _application,
            session.Content,
            new TuiInteractionPort(_application),
            session.Delivery,
            session.Actions,
            session.Flows,
            session.Library,
            session.Assistant,
            session.Catalog,
            session.Settings,
            notices,
            output);
        output.Attach(_root.Sink);
        session.Notified += OnNotice;
        session.TurnCompleted += OnTurnCompleted;
    }

    /// <summary>运行页面容器，返回即界面结束。页面循环的异常在界面结束后交给启动器。</summary>
    public void Run()
    {
        _application.Run(_root);

        if (_root.Failure is { } failure)
        {
            throw failure;
        }
    }

    /// <summary>先摘掉通知订阅，再释放页面容器，最后释放应用实例。</summary>
    public void Dispose()
    {
        _session.Notified -= OnNotice;
        _session.TurnCompleted -= OnTurnCompleted;
        _root.Dispose();
        _application.Dispose();
    }

    /// <summary>后台通知只交出投递动作，入队与上屏都发生在界面线程。</summary>
    private void OnNotice(ExecutionNotice notice) =>
        _inbox.Post(new Notice(notice.Text, ToneTable.Of(notice.Level)));

    /// <summary>后台轮次结束也只在界面线程入队一行，成功与失败各取展示层给出的一句与色调。</summary>
    private void OnTurnCompleted(DialogueTurnArrival arrival)
    {
        (string text, Tone tone) = AssistantResults.TurnNotice(arrival);
        _inbox.Post(new Notice(text, tone));
    }
}