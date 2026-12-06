using System.Collections.ObjectModel;
using Terminal.Gui.App;
using Terminal.Gui.Input;
using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;
using ErrorOr;
using Kuroe.Console.Diagnostics;
using Kuroe.Console.Input;
using Kuroe.Console.Navigation;
using Kuroe.Console.Notices;
using Kuroe.Console.Ports;
using Kuroe.Console.Presentation;
using Kuroe.Kernel.Tasks.Shared;

namespace Kuroe.Console.Views;

/// <summary>全屏界面的常驻外壳：标题行、主内容、详情或编辑、上下文操作、通知与状态栏六区同时存在，
/// 各区职责固定，页面动作由视图事件推进。页命令仍由执行端口承担，通知经同一条界面线程写出。</summary>
internal sealed class PageWindow : Window
{
    /// <summary>任务变化合并为一次重读的延迟毫秒数。</summary>
    private const int TaskRefreshDelayMilliseconds = 500;

    private string HelpText =>
        "F10 打开菜单；方向键移动，Enter 选择，Esc 关闭菜单。\n"
        + "正文中带动作的条目用方向键移动，Enter、空格或鼠标双击打开或执行。\n"
        + "表格与树中带动作的行与节点用方向键移动，Enter 或鼠标双击打开或执行；只读内容不参与选中。\n"
        + "操作列表用方向键移动，Enter 打开，Esc 返回上级。\n"
        + "Tab 在菜单栏、主内容、详情区与上下文操作之间移动焦点。\n"
        + "助手页输入框用 Enter 发送，Shift+Enter 换行，F2 也可发送。\n"
        + "表单用 Tab 切换字段，F2 或 Ctrl+Enter 提交。\n"
        + "正文可用方向键、PageUp、PageDown、Home、End 或鼠标滚轮滚动。\n"
        + $"{_preferences.RefreshKey} 刷新，{_preferences.NoticesKey} 显示或隐藏通知，"
        + $"{_preferences.OperationsKey} 展开或收起操作列，{_preferences.QuitKey} 退出。";

    private readonly IApplication _application;
    private readonly PageController _controller;
    private readonly PageRegionHost _main;
    private readonly PageRegionHost _detail;
    private readonly FrameView _detailFrame;
    private readonly AssistantWorkspaceView _chat;
    private readonly ListView _menu;
    private readonly FrameView _menuFrame;
    private readonly NoticeLogView _notice;
    private readonly NoticeQueue _notices;
    private readonly DiagnosticsReport _diagnostics;
    private readonly Label _breadcrumb;
    private readonly SpinnerView _spinner;
    private readonly TuiPreferences _preferences;
    private readonly int _noticeRows;
    private readonly CancellationTokenSource _lifetime = new();
    private int _busy;
    private bool _assistantRefreshPending;
    private bool _operationsExpanded;
    private bool _disposed;
    private bool _exiting;
    private bool _started;
    private string? _selectedLabel;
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
    /// <param name="preferences">外观与按键偏好，未给出时取默认值。</param>
    public PageWindow(
        IApplication application,
        IPageContent content,
        IInteractionPort interaction,
        IPageCommandPort commands,
        NoticeQueue notices,
        DiagnosticsReport diagnostics,
        TuiPreferences? preferences = null)
    {
        _application = application;
        _notices = notices;
        _diagnostics = diagnostics;
        _preferences = preferences ?? new TuiPreferences();
        _noticeRows = _preferences.NoticeRowCount;
        _controller = new PageController(content, interaction, commands);
        _controller.Changed += OnPageChanged;

        Title = "Kuroe";
        MenuBar menuBar = BuildMenuBar();
        _breadcrumb = new Label
        {
            X = 0,
            Y = 1,
            Width = Dim.Fill(),
            Height = PageLabels.TitleRows,
        };
        _spinner = new SpinnerView
        {
            X = Pos.AnchorEnd(12),
            Y = 1,
            Width = 12,
            Height = PageLabels.TitleRows,
            Visible = false,
        };
        _main = new PageRegionHost
        {
            X = 0,
            Y = PageLabels.TitleRows + 1,
            Width = Dim.Fill(),
            Height = Dim.Fill(PageLabels.BottomRowsOf(_noticeRows)),
        };
        _main.ActionInvoked += OnActionInvoked;
        _main.FormSubmitted += OnFormSubmitted;
        _detail = new PageRegionHost
        {
            X = 0,
            Y = 0,
            Width = Dim.Fill(),
            Height = Dim.Fill(),
        };
        _detail.ActionInvoked += OnActionInvoked;
        _detail.FormSubmitted += OnFormSubmitted;
        _detailFrame = new FrameView
        {
            Title = PageLabels.DetailSection,
            X = 0,
            Width = Dim.Fill(),
            Visible = false,
        };
        _detailFrame.Add(_detail);
        _chat = new AssistantWorkspaceView
        {
            X = 0,
            Y = PageLabels.TitleRows + 1,
            Width = Dim.Fill(),
            Height = Dim.Fill(PageLabels.BottomRowsOf(_noticeRows)),
            Visible = false,
        };
        _chat.ActionInvoked += OnActionInvoked;
        _chat.CommandInvoked += OnChatCommand;
        _chat.Submitted += OnChatSubmitted;
        _menu = new ListView
        {
            X = 0,
            Y = 0,
            Width = Dim.Fill(),
            Height = Dim.Fill(),
        };
        _menu.ViewportSettings |= ViewportSettingsFlags.HasVerticalScrollBar;
        _menu.Accepted += (_, _) => PickMenu();
        _menuFrame = new FrameView
        {
            Title = PageLabels.OperationSection,
            X = 0,
            Y = PageLabels.TitleRows + 1,
            Width = OperationsLayout.PreferredWidth,
            Height = Dim.Fill(PageLabels.BottomRowsOf(_noticeRows)),
        };
        _menuFrame.Add(_menu);
        _notice = new NoticeLogView(_noticeRows)
        {
            X = 0,
            Y = Pos.AnchorEnd(PageLabels.LogRowsOf(_noticeRows) + PageLabels.StatusRows),
            Width = Dim.Fill(),
            Height = PageLabels.LogRowsOf(_noticeRows),
        };
        StatusBar statusBar = BuildStatusBar();

        // Tab 顺序由子视图的加入顺序固定：菜单栏、主内容、详情区、上下文操作；
        // 通知区与状态栏显式不设焦点停靠点，因而不参与焦点。
        _notice.TabStop = TabBehavior.NoStop;
        statusBar.TabStop = TabBehavior.NoStop;
        _detailFrame.TabStop = TabBehavior.NoStop;
        _menuFrame.TabStop = TabBehavior.NoStop;
        _main.TabStop = TabBehavior.NoStop;
        Sink = _notice.Append;
        Add(menuBar, _breadcrumb, _spinner, _main, _detailFrame, _menuFrame, _chat, _notice, statusBar);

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
        SubViewsLaidOut += (_, _) => LayoutRegions();
    }

    /// <summary>通知写出的目标行，界面就绪后才接上。</summary>
    public Action<string, Tone> Sink { get; }

    /// <summary>页面动作抛出的异常，界面结束后由外壳交给启动器。</summary>
    public Exception? Failure { get; private set; }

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
                    new MenuItem(PageNames.Exit, _preferences.QuitKey, () => _ = RequestExitAsync()),
                ]),
        ]);

    /// <summary>状态栏用于显示当前上下文可用的常用按键，不重复菜单命令，也不注册按键绑定。</summary>
    private StatusBar BuildStatusBar() =>
        new(
        [
            new Shortcut(Key.Empty, "F10 菜单", null),
            new Shortcut(Key.Empty, "Enter 打开", null),
            new Shortcut(Key.Empty, "Esc 返回", null),
            new Shortcut(Key.Empty, $"{_preferences.RefreshKey} 刷新", null),
            new Shortcut(Key.Empty, $"{_preferences.OperationsKey} 操作", null),
            new Shortcut(Key.Empty, $"{_preferences.NoticesKey} 通知", null),
            new Shortcut(Key.Empty, $"{_preferences.QuitKey} 退出", null),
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

    /// <summary>页面变化后重绘标题、主内容、详情区与操作列表。</summary>
    private void OnPageChanged() => Render();

    private void Render()
    {
        PageNavigator navigator = _controller.Navigator;
        _breadcrumb.Text = PageLabels.TitleOf(navigator.Path.Title);
        IReadOnlyList<PageMenuItem> menu = navigator.Menu;
        PageShell shell = ShellOf(navigator);
        _chat.Visible = shell.Chat;
        _main.Visible = shell.Main;
        _detailFrame.Visible = shell.Detail;
        if (shell.Chat)
        {
            _shownPageKey = null;
            _chat.Show(navigator.Chat!, menu);
        }
        else
        {
            string pageKey = navigator.Path.Key;
            bool pageChanged = !string.Equals(_shownPageKey, pageKey, StringComparison.Ordinal);
            _shownPageKey = pageKey;
            _main.Show(navigator.Main, resetScroll: pageChanged);
            _detail.Show(navigator.Detail, resetScroll: pageChanged);
        }

        IReadOnlyList<string> labels = [.. menu.Select(item => item.Label)];
        int restored = PageSelection.Restore(labels, _selectedLabel);
        _selectedLabel = restored >= 0 ? labels[restored] : null;
        _menu.SetSource(new ObservableCollection<string>(labels));
        if (restored >= 0)
        {
            _menu.SelectedItem = restored;
        }

        LayoutRegions();
        SetNeedsDraw();
        _application.LayoutAndDraw();
    }

    /// <summary>正文区为通知区与状态栏预留的行数，通知区收起时只留状态栏。</summary>
    private int BottomRows =>
        _notice.Visible ? PageLabels.BottomRowsOf(_noticeRows) : PageLabels.StatusRows;

    /// <summary>主内容与详情区共用的可用行数，按布局期取到的实际高度给出。</summary>
    private int AvailableRows => Math.Max(0, Viewport.Height - PageLabels.TitleRows - 1 - BottomRows);

    /// <summary>本帧各区的落位，判定交给与界面库无关的纯函数。</summary>
    /// <param name="navigator">导航器。</param>
    private PageShell ShellOf(PageNavigator navigator) =>
        PageShellPolicy.Of(navigator.Chat is not null, navigator.Detail, AvailableRows);

    /// <summary>按布局期取到的可用宽度与高度定出六区落位：可用宽度足够时操作列并排显示并留出主内容的保底可读宽度，
    /// 不足时收起，只有展开时才以覆盖层出现在主内容之上；详情区高度由纯函数按内容行数与可用高度给出，
    /// 为空或可用高度不足时收起且不占位。</summary>
    private void LayoutRegions()
    {
        PageShell shell = ShellOf(_controller.Navigator);
        OperationsColumn column = OperationsLayout.Of(Math.Max(0, Viewport.Width));
        bool docked = !column.Collapsed;
        bool overlay = !docked && _operationsExpanded;
        int detailRows = shell.DetailRows;
        bool showDetail = shell.Detail;
        int operationsWidth = docked ? column.Width : OperationsLayout.PreferredWidth;

        _menuFrame.Visible = shell.Operations && (docked || overlay);
        _menuFrame.Width = operationsWidth;
        _menuFrame.X = Pos.AnchorEnd(operationsWidth);
        Dim regionWidth = Dim.Fill(docked ? operationsWidth : 0);
        _main.Width = regionWidth;
        _detailFrame.Width = regionWidth;
        _detailFrame.Visible = showDetail;
        _detailFrame.Height = detailRows;
        _detailFrame.Y = Pos.AnchorEnd(detailRows);
        _main.Height = Dim.Fill(BottomRows + detailRows);
        SetNeedsLayout();
        _application.LayoutAndDraw();
    }

    /// <summary>操作列表接受当前项，推进导航或执行命令。</summary>
    private void PickMenu()
    {
        if (_menu.SelectedItem is not { } index)
        {
            return;
        }

        IReadOnlyList<PageMenuItem> menu = _controller.Navigator.Menu;
        if (index < 0 || index >= menu.Count)
        {
            return;
        }

        _selectedLabel = menu[index].Label;
        CollapseOperations();
        _ = ApplyAsync(menu[index]);
    }

    private void OnActionInvoked(PageRowAction action) => _ = ActivateAsync(action);

    /// <summary>当前页的表单块，主内容优先。</summary>
    private PageFormBlock? CurrentForm => _main.Form ?? _detail.Form;

    /// <summary>当前页表单的可编辑字段取值，没有表单时为空。</summary>
    private IReadOnlyList<string>? FormValues() => _main.FormValues ?? _detail.FormValues;

    private void OnFormSubmitted() => _ = SubmitFormAsync();

    /// <summary>页面表单请求提交，命令结束后回到原页面并恢复焦点。</summary>
    private async Task SubmitFormAsync()
    {
        if (CurrentForm is not { } form)
        {
            return;
        }

        BeginBusy();

        try
        {
            await _controller.RunCommandAsync(
                form.Form.Submit,
                values: FormValues(),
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
            _chat.FocusComposer();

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
            await _controller.RunCommandAsync(PageCommand.SendMessage, input, _lifetime.Token)
                .ConfigureAwait(true);
            if (!_disposed)
            {
                _chat.FocusComposer();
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

    /// <summary>助手页可见时重读一次当前页；有页面动作在跑时留到该动作结束后再刷新。</summary>
    public void RefreshAssistant()
    {
        if (_disposed || _controller.Navigator.Chat is null)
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

    /// <summary>按焦点规则聚焦：对话工作区接管正文时交给工作区，其余按主内容、详情区、上下文操作依次退让。</summary>
    private void FocusPrimary()
    {
        PageNavigator navigator = _controller.Navigator;
        PageShell shell = ShellOf(navigator);
        PageShellFocus focus = PageShellPolicy.FocusOf(
            shell,
            navigator.Focus,
            PageRegionLayout.HasFocusable(navigator.Main),
            PageRegionLayout.HasFocusable(navigator.Detail));

        if (focus == PageShellFocus.Workspace)
        {
            _chat.FocusPrimary();
        }
        else if (focus == PageShellFocus.Main)
        {
            _main.FocusRegion();
        }
        else if (focus == PageShellFocus.Detail)
        {
            _detail.FocusRegion();
        }
        else if (_menuFrame.Visible)
        {
            _menu.SetFocus();
        }
    }

    private async Task ApplyAsync(PageMenuItem item)
    {
        BeginBusy();

        try
        {
            bool exit = await _controller.ApplyAsync(item, FormValues(), _lifetime.Token).ConfigureAwait(true);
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

    /// <summary>通知区在显示与收起之间切换，各区随之为底部让出或收回行数；主内容与详情区的落位
    /// 交给布局期重算，详情区高度随可用高度一并更新。</summary>
    private void ToggleNotice()
    {
        _notice.Visible = !_notice.Visible;
        Dim height = Dim.Fill(_notice.Visible ? PageLabels.BottomRowsOf(_noticeRows) : PageLabels.StatusRows);
        _menuFrame.Height = height;
        _chat.Height = height;
        SetNeedsLayout();
        LayoutRegions();
    }

    /// <summary>操作列在展开与收起之间切换：可用宽度不足时收起为覆盖层，展开后覆盖在主内容之上。</summary>
    private void ToggleOperations()
    {
        _operationsExpanded = !_operationsExpanded;
        LayoutRegions();
    }

    /// <summary>选中操作后按原路径执行并收起覆盖层，并排显示时保持不动。</summary>
    private void CollapseOperations()
    {
        if (_operationsExpanded)
        {
            _operationsExpanded = false;
            LayoutRegions();
        }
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
            _main.ActionInvoked -= OnActionInvoked;
            _main.FormSubmitted -= OnFormSubmitted;
            _detail.ActionInvoked -= OnActionInvoked;
            _detail.FormSubmitted -= OnFormSubmitted;
            _chat.ActionInvoked -= OnActionInvoked;
            _chat.CommandInvoked -= OnChatCommand;
            _chat.Submitted -= OnChatSubmitted;
            _lifetime.Cancel();
            _lifetime.Dispose();
        }

        base.Dispose(disposing);
    }
}

/// <summary>页面容器的固定行数、列宽与标题文案。</summary>
internal static class PageLabels
{
    /// <summary>层级标题占用的行数。</summary>
    public const int TitleRows = 1;

    /// <summary>通知区首行为区块标题占用的行数。</summary>
    public const int SectionRows = 1;

    /// <summary>通知区占用的行数：区块标题行加保留行数。</summary>
    public const int LogRows = SectionRows + NoticeLogView.Capacity;

    /// <summary>通知区占用的行数，按给出的保留行数计算。</summary>
    /// <param name="noticeRows">保留行数。</param>
    public static int LogRowsOf(int noticeRows) => SectionRows + Math.Max(0, noticeRows);

    /// <summary>状态栏占用的行数。</summary>
    public const int StatusRows = 1;

    /// <summary>正文区为通知区与状态栏预留的行数。</summary>
    public const int BottomRows = LogRows + StatusRows;

    /// <summary>正文区为通知区与状态栏预留的行数，按给出的通知保留行数计算。</summary>
    /// <param name="noticeRows">保留行数。</param>
    public static int BottomRowsOf(int noticeRows) => LogRowsOf(noticeRows) + StatusRows;

    /// <summary>正文区为通知区预留的行数。</summary>
    public const int ReservedRows = LogRows;

    /// <summary>通知区的区块标题。</summary>
    public const string NoticeSection = "通知";

    /// <summary>上下文操作区的区块标题。</summary>
    public const string OperationSection = "操作";

    /// <summary>详情区的区块标题。</summary>
    public const string DetailSection = "详情";

    /// <summary>带边框的区域在内容之外多占的行数：上边框（区块标题写在它上面）与下边框各一行。</summary>
    public const int FrameRows = 2;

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

    /// <summary>页面标题的入口名前缀。</summary>
    public const string TitlePrefix = "Kuroe — ";

    /// <summary>页面的层级标题文案。</summary>
    /// <param name="path">按层次连接的页面路径。</param>
    public static string TitleOf(string path) => TitlePrefix + path;
}