using Terminal.Gui.App;
using Terminal.Gui.Input;
using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;
using ErrorOr;
using Kuroe.Presentation;
using Kuroe.Presentation.Contract;
using Kuroe.Console.Notification;
using Kuroe.Application.Model;
using Kuroe.Console.ViewModel;

namespace Kuroe.Console.ViewComponent;

/// <summary>全屏界面的常驻外壳：菜单栏、页面模板与通知区。页面模板给出路径、正文与操作提示，
/// 页面动作由视图事件推进。页命令仍由执行端口承担，通知经同一条界面线程写出。</summary>
internal sealed class PageWindow : Window
{
    /// <summary>任务变化合并为一次重读的延迟毫秒数。</summary>
    private const int TaskRefreshDelayMilliseconds = 500;

    private string HelpText =>
        "F10 打开菜单；方向键移动，Enter 选择，Esc 关闭菜单。\n"
        + "正文中带动作的条目用方向键移动，Enter、空格或鼠标双击打开或执行。\n"
        + "表格与树中带动作的行与节点用方向键移动，Enter 或鼠标双击打开或执行；只读内容不参与选中。\n"
        + "操作列表用方向键移动，Enter 打开，Esc 返回上级。\n"
        + "Tab 在菜单栏、页面正文与上下文操作之间移动焦点，助手页在会话栏、消息流、输入栏、发送按钮与操作列表之间移动。\n"
        + "助手页输入框用 Enter 发送，Shift+Enter 换行，F2 也可发送；消息流中方向键在当前思考或工具块之间移动，Enter、空格或双击展开与折叠，左右键折叠与展开。\n"
        + "表单用 Tab 切换字段，F2 或 Ctrl+Enter 提交。\n"
        + "正文整体滚动时可用方向键、PageUp、PageDown、Home、End 或鼠标滚轮滚动。\n"
        + $"{_preferences.RefreshKey} 刷新，{_preferences.NoticesKey} 显示或隐藏通知，"
        + $"{_preferences.OperationsKey} 展开或收起操作列，{_preferences.QuitKey} 退出。";

    private readonly IApplication _application;
    private readonly IInteractionPort _interaction;
    private readonly ITuiSessionManagement _sessions;
    private readonly PageController _controller;
    private readonly PageTemplateView _template;
    private readonly NoticeLogView _notice;
    private readonly NoticeQueue _notices;
    private readonly DiagnosticsReport _diagnostics;
    private readonly SpinnerView _spinner;
    private readonly TuiPreferences _preferences;
    private readonly ConversationViewModel _conversation = new(() => new ChatMessage(
        FromUser: false,
        [ChatPart.Text.Of([new PageLine(AssistantLines.Assistant, Tone.Section)])]));
    private readonly int _noticeRows;
    private readonly CancellationTokenSource _lifetime = new();
    private int _busy;
    private bool _assistantRefreshPending;
    private bool _disposed;
    private bool _exiting;
    private bool _started;
    private string? _shownPageKey;
    private object? _taskRefreshToken;
    private bool _taskRefreshPending;
    private bool _taskRefreshInFlight;
    private TaskId? _taskRefreshTask;

    /// <param name="application">界面应用实例。</param>
    /// <param name="content">页面内容来源。</param>
    /// <param name="interaction">交互端口。</param>
    /// <param name="commands">页命令的执行端口。</param>
    /// <param name="notices">通知队列，启动期通知在首屏就绪后冲刷。</param>
    /// <param name="diagnostics">集中诊断出口。</param>
    /// <param name="sessions">本地会话管理端口。</param>
    /// <param name="preferences">外观与按键偏好，未给出时取默认值。</param>
    public PageWindow(
        IApplication application,
        IPageContent content,
        IInteractionPort interaction,
        IPageCommandPort commands,
        NoticeQueue notices,
        DiagnosticsReport diagnostics,
        ITuiSessionManagement sessions,
        TuiPreferences? preferences = null)
    {
        _application = application;
        _interaction = interaction;
        _sessions = sessions;
        _notices = notices;
        _diagnostics = diagnostics;
        _preferences = preferences ?? new TuiPreferences();
        _noticeRows = _preferences.NoticeRowCount;
        _controller = new PageController(content, interaction, commands);
        _controller.Changed += OnPageChanged;

        Title = "Kuroe";
        MenuBar menuBar = BuildMenuBar();
        _spinner = new SpinnerView
        {
            X = Pos.AnchorEnd(12),
            Y = PageTemplateView.PathRows,
            Width = 12,
            Height = PageTemplateView.PathRows,
            Visible = false,
        };
        _template = new PageTemplateView(_application)
        {
            X = 0,
            Y = PageTemplateView.PathRows,
            Width = Dim.Fill(),
            Height = Dim.Fill(),
        };
        _template.AttachWorkspace(_conversation);
        _template.ActionInvoked += OnActionInvoked;
        _template.FormSubmitted += OnFormSubmitted;
        _template.OperationInvoked += OnOperationInvoked;
        _template.ChatCommandInvoked += OnChatCommand;
        _template.ChatSubmitted += OnChatSubmitted;
        _notice = new NoticeLogView(_noticeRows)
        {
            X = 0,
            Y = Pos.AnchorEnd(PageLabels.LogRowsOf(_noticeRows) + PageTemplateView.HintRows),
            Width = Dim.Fill(),
            Height = PageLabels.LogRowsOf(_noticeRows),
            // 通知区不设焦点停靠点，因而不参与焦点；页面模板内部固定自定义 Tab 顺序。
            TabStop = TabBehavior.NoStop
        };
        Sink = _notice.Append;
        Add(menuBar, _template, _spinner, _notice);

        AddCommand(Command.Quit, context =>
        {
            _ = RequestExitAsync();

            return true;
        });
        AddCommand(Command.Cancel, context =>
        {
            _ = EscapeAsync();

            return true;
        });
        AddCommand(Command.Refresh, context =>
        {
            _ = RunAsync(_controller.RefreshAsync(_lifetime.Token));

            return true;
        });
        AddCommand(Command.Toggle, context =>
        {
            ToggleNotice();

            return true;
        });
        AddCommand(Command.Context, context =>
        {
            ShowHelp();

            return true;
        });
        AddCommand(Command.Expand, context =>
        {
            ToggleOperations();

            return true;
        });
        KeyBindings.Add(Key.Esc, Command.Cancel);
        KeyBindings.Add(_preferences.QuitKey, Command.Quit);
        KeyBindings.Add(_preferences.RefreshKey, Command.Refresh);
        KeyBindings.Add(_preferences.NoticesKey, Command.Toggle);
        KeyBindings.Add(_preferences.HelpKey, Command.Context);
        KeyBindings.Add(_preferences.OperationsKey, Command.Expand);

        Initialized += (_, _) => _ = StartAsync();
    }

    /// <summary>通知写出的目标行，界面就绪后才接上。</summary>
    public Action<string, Tone> Sink { get; }

    /// <summary>页面动作抛出的异常，界面结束后由外壳交给启动器。</summary>
    public Exception? Failure { get; private set; }

    /// <summary>界面请求的会话动作，未请求时为空。</summary>
    public TuiShellRequest? Requested { get; private set; }

    /// <summary>菜单栏的固定入口与全局命令。</summary>
    private MenuBar BuildMenuBar() =>
        new(
        [
            new MenuBarItem(
                "_页面",
                [
                    new MenuItem(PageNames.Assistant, action: () => _ = OpenRootAsync(PageNames.Assistant)),
                    new MenuItem(PageNames.Tasks, action: () => _ = OpenRootAsync(PageNames.Tasks)),
                    new MenuItem(PageNames.Flows, action: () => _ = OpenRootAsync(PageNames.Flows)),
                    new MenuItem(PageNames.Tools, action: () => _ = OpenRootAsync(PageNames.Tools)),
                    new MenuItem(PageNames.Catalog, action: () => _ = OpenRootAsync(PageNames.Catalog)),
                    new MenuItem(PageNames.Settings, action: () => _ = OpenRootAsync(PageNames.Settings)),
                ]),
            new MenuBarItem(
                "_视图",
                [
                    new MenuItem(PageNames.Refresh, action: () => _ = RunAsync(_controller.RefreshAsync(_lifetime.Token))),
                    new MenuItem(
                        PageLabels.OperationSection,
                        _preferences.OperationsKey,
                        ToggleOperations),
                    new MenuItem("通知", action: ToggleNotice),
                    new MenuItem("快捷键", action: ShowHelp),
                ]),
            new MenuBarItem(
                "_文件",
                [
                    new MenuItem(
                        TuiStartupSelector.WorkDirectoryChoice,
                        action: SwitchWorkDirectory),
                    new MenuItem(
                        TuiStartupSelector.ServerChoice,
                        action: SwitchServer),
                    new MenuItem(TuiSessionMenu.Title, action: ManageSessions),
                    new MenuItem(PageNames.Exit, _preferences.QuitKey, () => _ = RequestExitAsync()),
                ]),
        ]);

    /// <summary>首次进入时读取主菜单并冲刷启动期通知。</summary>
    private async Task StartAsync()
    {
        if (_started)
        {
            return;
        }

        _started = true;
        BeginBusy();

        try
        {
            await _controller.StartAsync(_lifetime.Token).ConfigureAwait(true);
            if (_disposed)
            {
                return;
            }

            _notices.Flush();
            FocusPrimary();
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested)
        {
            // 界面释放会取消首次读取。
        }
        catch (Exception ex)
        {
            if (!_disposed)
            {
                Failure = ex;
                _diagnostics.Reject([Error.Failure(TuiErrorCodes.Internal, ex.Message)]);
                _application.RequestStop(this);
            }
        }
        finally
        {
            EndBusy();
        }
    }

    /// <summary>页面变化后重绘路径、正文、操作列表与底部提示。</summary>
    private void OnPageChanged() => Render();

    private void Render()
    {
        PageNavigator navigator = _controller.Navigator;
        IReadOnlyList<PageMenuItem> menu = navigator.Menu;
        _template.ShowPath(navigator.Path);
        _template.ShowHints(HintsOf(navigator));
        switch (navigator.Content)
        {
            case PageContent.ChatPage chat:
                _shownPageKey = null;
                _template.ShowWorkspace(chat.Chat, menu);

                break;

            case { } page:
                string pageKey = navigator.Path.Key;
                bool pageChanged = !string.Equals(_shownPageKey, pageKey, StringComparison.Ordinal);
                _shownPageKey = pageKey;
                _template.ShowPage(page, resetScroll: pageChanged);
                _template.ShowOperations(menu);

                break;

            default:
                _shownPageKey = null;
                _template.ShowPage(new PageContent.BlockPage([]), resetScroll: true);
                _template.ShowOperations(menu);

                break;
        }

        LayoutNotice();
        SetNeedsDraw();
        _application.LayoutAndDraw();
    }

    /// <summary>当前页底部可用的操作提示。</summary>
    /// <param name="navigator">导航器。</param>
    private List<PageHint> HintsOf(PageNavigator navigator)
    {
        List<PageHint> hints =
        [
            new("F10", "菜单"),
            new("Esc", navigator.Current.IsRoot ? "退出" : "返回"),
            new(_preferences.RefreshKey.ToString(), "刷新"),
        ];
        if (navigator.Content is PageContent.ChatPage)
        {
            hints.Add(new("Enter", "发送或展开折叠"));
            hints.Add(new("←/→", "折叠或展开"));
            hints.Add(new("Shift+Enter", "换行"));
            hints.Add(new("F2", "发送"));
        }
        else
        {
            hints.Add(new(_preferences.OperationsKey.ToString(), "操作"));
            if (TimelineShown(navigator.Content))
            {
                hints.Add(new("Enter", "展开或折叠"));
                hints.Add(new("←/→", "折叠或展开"));
            }
            else
            {
                hints.Add(new("Enter", "打开"));
            }

            if (navigator.Content is PageContent.FormPage)
            {
                hints.Add(new("Tab", "切换字段"));
                hints.Add(new("F2/Ctrl+Enter", "提交"));
            }
        }

        hints.Add(new(_preferences.NoticesKey.ToString(), "通知"));
        hints.Add(new(_preferences.QuitKey.ToString(), "退出"));

        return hints;
    }

    /// <summary>页面正文是否含时间线段。</summary>
    /// <param name="view">页面内容。</param>
    private static bool TimelineShown(PageContent? view) => view switch
    {
        PageContent.BlockPage block => block.Segments.Any(segment => segment is PageSegment.Timeline),
        PageContent.FormPage form => form.Segments.Any(segment => segment is PageSegment.Timeline),
        _ => false,
    };

    /// <summary>通知区位于正文与操作提示之间，显示时占用自身行数，隐藏时让出这些行。</summary>
    private void LayoutNotice()
    {
        int footerRows = _template.HasHints ? PageTemplateView.HintRows : 0;
        int noticeRows = _notice.Visible ? PageLabels.LogRowsOf(_noticeRows) : 0;
        _template.ShowNoticeRows(noticeRows);
        _notice.Y = Pos.AnchorEnd(footerRows + noticeRows);
        _notice.Height = noticeRows;
    }

    private void OnOperationInvoked(PageMenuItem item) => _ = ApplyAsync(item);

    private void OnActionInvoked(PageRowAction action) => _ = ActivateAsync(action);

    private void OnFormSubmitted() => _ = SubmitFormAsync();

    /// <summary>页面表单请求提交，命令结束后回到原页面并恢复焦点。</summary>
    private async Task SubmitFormAsync()
    {
        if (_template.Form is not { } form)
        {
            return;
        }

        BeginBusy();

        try
        {
            await _controller.RunCommandAsync(
                form.Submit,
                values: _template.FormValues,
                cancellationToken: _lifetime.Token).ConfigureAwait(true);
            if (!_disposed)
            {
                FocusPrimary();
            }
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested)
        {
            // 界面释放会取消本轮动作。
        }
        catch (Exception ex)
        {
            if (!_disposed)
            {
                _diagnostics.Reject([Error.Failure(TuiErrorCodes.Internal, ex.Message)]);
            }
        }
        finally
        {
            EndBusy();
        }
    }

    private void OnChatCommand(PageMenuItem item)
    {
        if (item.Action == PageAction.Command && item.Command == PageCommandKind.SendMessage)
        {
            _template.FocusPrimary();

            return;
        }

        _ = ApplyAsync(item);
    }

    private void OnChatSubmitted(string text) => _ = SendChatAsync(text);

    /// <summary>把输入栏的一条消息交给页面命令端口，命令完成后回到输入栏。</summary>
    /// <param name="text">输入栏提交的文本。</param>
    private async Task SendChatAsync(string text)
    {
        if (MultilineText.Submitted(text) is not { } input || string.IsNullOrWhiteSpace(input))
        {
            return;
        }

        BeginBusy();

        try
        {
            await _controller.RunCommandAsync(_conversation.Composer.Submit, input, _lifetime.Token)
                .ConfigureAwait(true);
            if (!_disposed)
            {
                _template.ClearAssistantComposer();
                _template.FocusPrimary();
            }
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested)
        {
            // 界面释放会取消本轮动作。
        }
        catch (Exception ex)
        {
            if (!_disposed)
            {
                _diagnostics.Reject([Error.Failure(TuiErrorCodes.Internal, ex.Message)]);
            }
        }
        finally
        {
            EndBusy();
        }
    }

    /// <summary>任务变化到达：当前页受影响时合并一次后台重读，不显示忙碌指示。</summary>
    /// <param name="task">发生变化的任务号。</param>
    public void TaskChanged(TaskId task)
    {
        if (_disposed || !_controller.AffectedBy(task))
        {
            return;
        }

        _taskRefreshTask = task;
        _taskRefreshPending = true;
        ScheduleTaskRefresh();
    }

    /// <summary>接收一条会话流式更新，交给长期持有的会话 ViewModel；非当前会话的更新在 ViewModel 内忽略。</summary>
    /// <param name="update">流式更新。</param>
    public void StreamChanged(DialogueStreamUpdate update)
    {
        if (_disposed)
        {
            return;
        }

        string previousKey = _conversation.Key;
        _conversation.ApplyStream(update);
        _template.RefreshWorkspace();
        if (!string.Equals(previousKey, _conversation.Key, StringComparison.Ordinal))
        {
            RefreshAssistant();
        }
    }

    /// <summary>一轮结束：结束流式消息并重读历史。</summary>
    public void CompleteTurn()
    {
        _template.EndAssistantStream();
        RefreshAssistant();
    }

    /// <summary>助手页可见时重读一次当前页；有页面动作在跑时留到该动作结束后再刷新。</summary>
    public void RefreshAssistant()
    {
        if (_disposed || _controller.Navigator.Content is not PageContent.ChatPage)
        {
            return;
        }

        if (_busy > 0 || _controller.Busy)
        {
            _assistantRefreshPending = true;

            return;
        }

        _ = RunAsync(_controller.RefreshAsync(_lifetime.Token));
    }

    /// <summary>登记一次合并后的任务重读，已有延迟或正在重读时不重复登记。</summary>
    private void ScheduleTaskRefresh()
    {
        if (_disposed || _taskRefreshInFlight || _taskRefreshToken is not null || !_taskRefreshPending)
        {
            return;
        }

        _taskRefreshToken = _application.AddTimeout(
            TimeSpan.FromMilliseconds(TaskRefreshDelayMilliseconds),
            OnTaskRefreshTimeout);
    }

    /// <summary>延迟到达：页面动作在跑时留到动作结束后，否则发起一次不显示忙碌指示的重读。</summary>
    private bool OnTaskRefreshTimeout()
    {
        _taskRefreshToken = null;
        if (_disposed)
        {
            return false;
        }

        if (_busy > 0 || _controller.Busy)
        {
            ScheduleTaskRefresh();

            return false;
        }

        if (!_taskRefreshPending
            || _taskRefreshTask is not { } task
            || !_controller.AffectedBy(task))
        {
            _taskRefreshPending = false;
            _taskRefreshTask = null;

            return false;
        }

        _taskRefreshPending = false;
        _taskRefreshTask = null;
        _taskRefreshInFlight = true;
        _ = RefreshAfterTaskChangeAsync();

        return false;
    }

    /// <summary>后台重读当前页，失败写入集中诊断；重读期间到达的变化留到结束后再合并。</summary>
    private async Task RefreshAfterTaskChangeAsync()
    {
        try
        {
            await _controller.RefreshAsync(_lifetime.Token).ConfigureAwait(true);
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested)
        {
            // 界面释放会取消本轮重读。
        }
        catch (Exception ex)
        {
            if (!_disposed)
            {
                _diagnostics.Reject([Error.Failure(TuiErrorCodes.Internal, ex.Message)]);
            }
        }
        finally
        {
            _taskRefreshInFlight = false;
            ScheduleTaskRefresh();
        }
    }

    private async Task ActivateAsync(PageRowAction action)
    {
        BeginBusy();

        try
        {
            bool exit = await _controller.ActivateAsync(action, _lifetime.Token).ConfigureAwait(true);
            if (exit && !_disposed)
            {
                _application.RequestStop(this);
            }

            if (!_disposed)
            {
                FocusPrimary();
            }
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested)
        {
            // 界面释放会取消本轮动作。
        }
        catch (Exception ex)
        {
            if (!_disposed)
            {
                _diagnostics.Reject([Error.Failure(TuiErrorCodes.Internal, ex.Message)]);
            }
        }
        finally
        {
            EndBusy();
        }
    }

    /// <summary>把焦点交给页面模板：助手页交给工作区，其余优先正文，再退到上下文操作。</summary>
    private void FocusPrimary() => _template.FocusPrimary();

    private async Task ApplyAsync(PageMenuItem item)
    {
        BeginBusy();

        try
        {
            bool exit = await _controller.ApplyAsync(item, _template.FormValues, _lifetime.Token).ConfigureAwait(true);
            if (exit && !_disposed)
            {
                _application.RequestStop(this);
            }

            if (!_disposed)
            {
                FocusPrimary();
            }
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested)
        {
            // 界面释放会取消本轮动作。
        }
        catch (Exception ex)
        {
            if (!_disposed)
            {
                _diagnostics.Reject([Error.Failure(TuiErrorCodes.Internal, ex.Message)]);
            }
        }
        finally
        {
            EndBusy();
        }
    }

    /// <summary>重连、事件断档或连接状态变化后重新读取当前页面（含主菜单）；助手页同时重读会话历史。</summary>
    public void Resync()
    {
        if (_disposed)
        {
            return;
        }

        _ = RunAsync(_controller.ResyncAsync(_lifetime.Token));
    }

    private async Task RunAsync(Task action)
    {
        BeginBusy();

        try
        {
            await action.ConfigureAwait(true);
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested)
        {
            // 界面释放会取消本轮动作。
        }
        catch (Exception ex)
        {
            if (!_disposed)
            {
                _diagnostics.Reject([Error.Failure(TuiErrorCodes.Internal, ex.Message)]);
            }
        }
        finally
        {
            EndBusy();
        }
    }

    private async Task OpenRootAsync(string name)
    {
        await RunAsync(_controller.OpenRootAsync(name, _lifetime.Token)).ConfigureAwait(true);
        if (!_disposed)
        {
            FocusPrimary();
        }
    }

    /// <summary>请求切换工作目录：选择目录后立即结束当前界面，由启动器切换会话。</summary>
    private void SwitchWorkDirectory()
    {
        if (_disposed)
        {
            return;
        }

        if (TuiStartupSelector.ChooseDirectory(_interaction) is { } target)
        {
            Request(new TuiShellRequest.Switch(target));
        }
    }

    /// <summary>请求连接服务器：读入合法地址后立即结束当前界面，由启动器切换会话。</summary>
    private void SwitchServer()
    {
        if (_disposed)
        {
            return;
        }

        if (TuiStartupSelector.ChooseServer(_application, _interaction) is { } target)
        {
            Request(new TuiShellRequest.Switch(target));
        }
    }

    /// <summary>打开本地会话管理：切换已有会话或关闭会话；关闭其他会话不重建当前界面。</summary>
    private void ManageSessions() => _ = ManageSessionsAsync();

    private async Task ManageSessionsAsync()
    {
        if (_disposed)
        {
            return;
        }

        if (_sessions.LocalSessions.Count == 0)
        {
            _diagnostics.Note(TuiSessionMenu.Empty);
            _application.LayoutAndDraw();

            return;
        }

        try
        {
            switch (TuiSessionMenu.Choose(_sessions, _interaction))
            {
                case TuiSessionMenuAction.Switch switched:
                    Request(new TuiShellRequest.Switch(
                        new TuiSessionTarget.LocalWorkspace(switched.WorkingDirectory)));

                    break;

                case TuiSessionMenuAction.Close { Current: true } close:
                    Request(new TuiShellRequest.CloseLocal(close.WorkingDirectory));

                    break;

                case TuiSessionMenuAction.Close { Current: false } other:
                    await _sessions.CloseLocalAsync(other.WorkingDirectory).ConfigureAwait(true);
                    if (!_disposed)
                    {
                        _diagnostics.Result(TuiSessionMenu.Closed(other.WorkingDirectory));
                        _application.LayoutAndDraw();
                    }

                    break;
            }
        }
        catch (Exception ex)
        {
            if (!_disposed)
            {
                _diagnostics.Reject([Error.Failure(TuiErrorCodes.Internal, ex.Message)]);
            }
        }
    }

    private void Request(TuiShellRequest request)
    {
        Requested = request;
        _application.RequestStop(this);
    }

    private async Task RequestExitAsync()
    {
        if (_exiting || _disposed)
        {
            return;
        }

        _exiting = true;

        try
        {
            if (_controller.ConfirmedExit() && !_disposed)
            {
                _application.RequestStop(this);
            }
        }
        finally
        {
            _exiting = false;
        }

        await Task.CompletedTask;
    }

    /// <summary>Esc 在主菜单进入退出确认，在其余页面返回上级。</summary>
    private async Task EscapeAsync()
    {
        if (_controller.Navigator.Current.IsRoot)
        {
            await RequestExitAsync();

            return;
        }

        await RunAsync(_controller.BackAsync(_lifetime.Token)).ConfigureAwait(true);
        if (!_disposed)
        {
            FocusPrimary();
        }
    }

    /// <summary>通知区在显示与收起之间切换；通知浮在正文底部，不改变模板三段的行数。</summary>
    private void ToggleNotice()
    {
        _notice.Visible = !_notice.Visible;
        LayoutNotice();
        SetNeedsLayout();
        SetNeedsDraw();
        _application.LayoutAndDraw();
    }

    /// <summary>上下文操作列在展开与收起之间切换，宽度不足时以覆盖层出现在正文之上。</summary>
    private void ToggleOperations()
    {
        _template.ToggleOperations();
        _application.LayoutAndDraw();
    }

    private void BeginBusy()
    {
        if (_disposed)
        {
            return;
        }

        _busy++;
        _spinner.Visible = true;
        _spinner.AutoSpin = true;
        SetNeedsDraw();
        _application.LayoutAndDraw();
    }

    private void EndBusy()
    {
        _busy = Math.Max(0, _busy - 1);
        if (_disposed || _busy > 0)
        {
            return;
        }

        _spinner.AutoSpin = false;
        _spinner.Visible = false;
        SetNeedsDraw();
        _application.LayoutAndDraw();

        if (_assistantRefreshPending)
        {
            _assistantRefreshPending = false;
            RefreshAssistant();
        }
    }

    private void ShowHelp() => MessageBox.Query(_application, "快捷键", HelpText, "确定");

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _disposed = true;
            _assistantRefreshPending = false;
            if (_taskRefreshToken is { } token)
            {
                _application.RemoveTimeout(token);
            }

            _taskRefreshToken = null;
            _taskRefreshPending = false;
            _taskRefreshInFlight = false;
            _taskRefreshTask = null;
            _controller.Changed -= OnPageChanged;
            _template.ActionInvoked -= OnActionInvoked;
            _template.FormSubmitted -= OnFormSubmitted;
            _template.OperationInvoked -= OnOperationInvoked;
            _template.ChatCommandInvoked -= OnChatCommand;
            _template.ChatSubmitted -= OnChatSubmitted;
            _lifetime.Cancel();
            _lifetime.Dispose();
        }

        base.Dispose(disposing);
    }
}

/// <summary>页面容器的固定行数、列宽与区块标题。</summary>
internal static class PageLabels
{
    /// <summary>通知区首行为区块标题占用的行数。</summary>
    public const int SectionRows = 1;

    /// <summary>通知区占用的行数：区块标题行加保留行数。</summary>
    public const int LogRows = SectionRows + NoticeLogView.Capacity;

    /// <summary>通知区占用的行数，按给出的保留行数计算。</summary>
    /// <param name="noticeRows">保留行数。</param>
    public static int LogRowsOf(int noticeRows) => SectionRows + Math.Max(0, noticeRows);

    /// <summary>通知区的区块标题。</summary>
    public const string NoticeSection = "通知";

    /// <summary>上下文操作区的区块标题。</summary>
    public const string OperationSection = "操作";

    /// <summary>助手工作区会话栏的区块标题。</summary>
    public const string SessionSection = "会话";

    /// <summary>助手工作区左栏的宽度。</summary>
    public const int ChatSidebarWidth = 30;

    /// <summary>助手工作区输入栏占用的行数。</summary>
    public const int ChatComposerRows = 5;

    /// <summary>助手工作区发送按钮的宽度。</summary>
    public const int ChatSendWidth = 8;

    /// <summary>助手工作区操作栏占用的行数，按菜单项数计算并限制在可读范围。</summary>
    /// <param name="menuCount">菜单项数。</param>
    public static int ChatOperationRows(int menuCount) => Math.Clamp(menuCount + 2, 5, 8);
}
