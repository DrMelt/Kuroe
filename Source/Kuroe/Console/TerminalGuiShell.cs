using ErrorOr;
using Terminal.Gui.App;
using Kuroe.Console.Diagnostic;
using Kuroe.Console.Notification;
using Kuroe.Console.PortContract;
using Kuroe.Console.Presentation;
using Kuroe.Console.ViewComponent;
using Kuroe.Kernel.Execution.Contract.Notice;
using Kuroe.Kernel.TaskModel.Presentation.Contract;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Console;

/// <summary>全屏界面的真实实现：由会话构造，建立 Terminal.Gui 实例并初始化，运行页面容器后释放。
/// 会话的后台通知只经界面线程投递端口入队，界面占用期间排队，界面空闲或离开页面时冲刷，不直接写屏幕。
/// 启动提示与恢复错误先进入通知队列，页面初始化后按轮次显示。页命令路由与集中诊断出口在此装配。</summary>
internal sealed class TerminalGuiShell : ITuiShell
{
    private readonly ITuiSession _session;
    private readonly IApplication _application;
    private readonly UiDispatcher _dispatcher;
    private readonly OutputView _output;
    private readonly NoticeInbox _inbox;
    private readonly PageWindow _root;

    /// <param name="session">会话，交出页面内容来源、五类端口与两类后台通知。</param>
    /// <param name="startupNotices">启动提示与恢复错误。</param>
    public TerminalGuiShell(ITuiSession session, IReadOnlyList<Error> startupNotices)
    {
        _session = session;
        TuiPreferences preferences = TuiPreferences.FromEnvironment();
        TuiTheme.Apply(preferences.Theme);
        _application = Application.Create().Init();
        PageWindow? root = null;
        try
        {
            _dispatcher = new UiDispatcher(_application);
            _output = new OutputView(_dispatcher);
            NoticeQueue notices = new(_output);
            TuiInteractionPort interaction = new(_application);
            DiagnosticsReport diagnostics = new(_output);
            IPageCommandPort commands = new TaskCommandRouter(
                session.Delivery,
                session.Actions,
                session.Flows,
                session.Library,
                interaction,
                diagnostics,
                session.Assistant,
                session.Catalog,
                session.Settings);
            _inbox = new NoticeInbox(_dispatcher, notices);
            foreach (Error notice in startupNotices)
            {
                Tone tone = notice.Type == ErrorType.Failure ? Tone.Error : Tone.Hint;
                notices.Enqueue(new Notice(notice.Description, tone));
            }

            _root = new PageWindow(
                _application,
                session.Content,
                interaction,
                commands,
                notices,
                diagnostics,
                preferences);
            root = _root;
            _output.Attach(_root.Sink);
            session.Notified += OnNotice;
            session.TurnCompleted += OnTurnCompleted;
            session.TaskChanged += OnTaskChanged;
            session.RecordChanged += OnRecordChanged;
        }
        catch
        {
            root?.Dispose();
            _application.Dispose();
            throw;
        }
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
        _session.TaskChanged -= OnTaskChanged;
        _session.RecordChanged -= OnRecordChanged;
        _output.Detach();
        _root.Dispose();
        _application.Dispose();
    }

    /// <summary>后台通知只交出投递动作，入队与上屏都发生在界面线程。</summary>
    private void OnNotice(ExecutionNotice notice) =>
        _inbox.Post(new Notice(notice.Text, ToneTable.Of(notice.Level)));

    /// <summary>任务变化只交出投递动作，相关性判断与重读都发生在界面线程。</summary>
    private void OnTaskChanged(TaskId task) =>
        _dispatcher.Post(() => _root.TaskChanged(task));

    /// <summary>记录变化只交出投递动作，过滤与流式更新都发生在界面线程。</summary>
    private void OnRecordChanged(ProcessRecordChange change) =>
        _dispatcher.Post(() => _root.RecordChanged(change));

    /// <summary>后台轮次结束也只在界面线程入队一行，成功与失败各取展示层给出的一句与色调。</summary>
    private void OnTurnCompleted(DialogueTurnArrival arrival)
    {
        (string text, Tone tone) = AssistantResults.TurnNotice(arrival);
        _inbox.Post(new Notice(text, tone), () => _root.CompleteTurn());
    }
}
