using ErrorOr;
using Terminal.Gui.App;
using Kuroe.Presentation;
using Kuroe.Presentation.Contract;
using Kuroe.Transport.Client.Contract;
using Kuroe.Application.Model;
using Kuroe.Console.Notification;
using Kuroe.Console.ViewComponent;

namespace Kuroe.Console;

/// <summary>全屏界面的真实实现：由客户端会话构造，建立 Terminal.Gui 实例并初始化，运行页面容器后释放。
/// 客户端会话的后台通知只经界面线程投递端口入队，页面初始化后按轮次显示。</summary>
internal sealed class TerminalGuiShell : ITuiShell
{
    private readonly IClientSession _session;
    private readonly IApplication _application;
    private readonly UiDispatcher _dispatcher;
    private readonly OutputView _output;
    private readonly NoticeInbox _inbox;
    private readonly PageWindow _root;

    /// <param name="session">客户端会话。</param>
    /// <param name="startupNotices">启动提示与恢复错误。</param>
    /// <param name="sessions">本地会话管理端口。</param>
    public TerminalGuiShell(
        IClientSession session,
        IReadOnlyList<Error> startupNotices,
        ITuiSessionManagement sessions)
    {
        _session = session;
        TuiPreferences preferences = TuiPreferences.FromEnvironment();
        TuiTheme.Apply(preferences.Theme);
        _application = Terminal.Gui.App.Application.Create().Init();
        PageWindow? root = null;
        try
        {
            _dispatcher = new UiDispatcher(_application);
            _output = new OutputView(_dispatcher);
            NoticeQueue notices = new(_output);
            TuiInteractionPort interaction = new(_application);
            DiagnosticsReport diagnostics = new(_output);
            IPageCommandPort commands = new TaskCommandRouter(session, interaction, diagnostics);
            _inbox = new NoticeInbox(_dispatcher, notices);
            foreach (Error notice in startupNotices)
            {
                Tone tone = notice.Type == ErrorType.Failure ? Tone.Error : Tone.Hint;
                notices.Enqueue(new Notice(notice.Description, tone));
            }

            _root = new PageWindow(
                _application,
                new PageSource(session),
                interaction,
                commands,
                notices,
                diagnostics,
                sessions,
                preferences);
            root = _root;
            _output.Attach(_root.Sink);
            session.NoticeReceived += OnNotice;
            session.TurnCompleted += OnTurnCompleted;
            session.TaskChanged += OnTaskChanged;
            session.StreamChanged += OnStreamChanged;
            session.ResyncRequired += OnResyncRequired;
            session.ConnectionChanged += OnConnectionChanged;
        }
        catch
        {
            root?.Dispose();
            _application.Dispose();
            throw;
        }
    }

    /// <inheritdoc/>
    public TuiShellRequest? Run()
    {
        _application.Run(_root);

        if (_root.Failure is { } failure)
        {
            throw failure;
        }

        return _root.Requested;
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _session.NoticeReceived -= OnNotice;
        _session.TurnCompleted -= OnTurnCompleted;
        _session.TaskChanged -= OnTaskChanged;
        _session.StreamChanged -= OnStreamChanged;
        _session.ResyncRequired -= OnResyncRequired;
        _session.ConnectionChanged -= OnConnectionChanged;
        _output.Detach();
        _root.Dispose();
        _application.Dispose();
    }

    private void OnNotice(ExecutionNotice notice) =>
        _inbox.Post(new Notice(notice.Text, ToneTable.Of(notice.Level)));

    private void OnTaskChanged(TaskId task) =>
        _dispatcher.Post(() => _root.TaskChanged(task));

    private void OnStreamChanged(DialogueStreamUpdate update) =>
        _dispatcher.Post(() => _root.StreamChanged(update));

    private void OnTurnCompleted(DialogueTurnArrival arrival)
    {
        (string text, Tone tone) = AssistantResults.TurnNotice(arrival);
        _inbox.Post(new Notice(text, tone), _root.CompleteTurn);
    }

    private void OnResyncRequired() =>
        _dispatcher.Post(_root.Resync);

    private void OnConnectionChanged(ClientConnectionChange change) =>
        _dispatcher.Post(() =>
        {
            if (change.State == ClientConnectionState.Reconnecting)
            {
                _inbox.Post(new Notice("连接中断，正在重连。", Tone.Warning));
            }
            else if (change.State == ClientConnectionState.Connected)
            {
                _inbox.Post(new Notice("连接已恢复。", Tone.Success));
            }

            _root.Resync();
        });
}
