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

namespace Kuroe.Console.Views;

/// <summary>全屏界面的常驻外壳：菜单栏、层级标题、正文、页面操作、通知与状态栏同时存在，
/// 页面动作由视图事件推进。页命令仍由执行端口承担，通知经同一条界面线程写出。</summary>
internal sealed class PageWindow : Window
{
    private string HelpText =>
        "F10 打开菜单；方向键移动，Enter 选择，Esc 关闭菜单。\n"
        + "正文中带动作的行用方向键移动，Enter、空格或鼠标双击打开或执行。\n"
        + "操作列表用方向键移动，Enter 打开，Esc 返回上级。\n"
        + "助手页输入框用 Enter 发送，Shift+Enter 换行，F2 也可发送。\n"
        + "正文可用方向键、PageUp、PageDown、Home、End 或鼠标滚轮滚动。\n"
        + $"{_preferences.RefreshKey} 刷新，{_preferences.NoticesKey} 显示或隐藏通知，"
        + $"{_preferences.QuitKey} 退出。";

    private readonly IApplication _application;
    private readonly PageController _controller;
    private readonly PageBodyHost _body;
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
    private bool _disposed;
    private bool _exiting;
    private bool _started;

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
            Height = 1,
        };
        _spinner = new SpinnerView
        {
            X = Pos.AnchorEnd(12),
            Y = 1,
            Width = 12,
            Height = 1,
            Visible = false,
        };
        _body = new PageBodyHost
        {
            X = 0,
            Y = 2,
            Width = Dim.Fill(PageLabels.MenuWidth),
            Height = Dim.Fill(PageLabels.BottomRowsOf(_noticeRows)),
        };
        _body.RowActivated += OnRowActivated;
        _chat = new AssistantWorkspaceView
        {
            X = 0,
            Y = 2,
            Width = Dim.Fill(),
            Height = Dim.Fill(PageLabels.BottomRowsOf(_noticeRows)),
            Visible = false,
        };
        _chat.ActionInvoked += OnChatAction;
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
            X = Pos.AnchorEnd(PageLabels.MenuWidth),
            Y = 2,
            Width = PageLabels.MenuWidth,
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
        Sink = _notice.Append;
        Add(menuBar, _breadcrumb, _spinner, _body, _menuFrame, _chat, _notice, statusBar);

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
        KeyBindings.Add(Key.Esc, Command.Cancel);
        KeyBindings.Add(_preferences.QuitKey, Command.Quit);
        KeyBindings.Add(_preferences.RefreshKey, Command.Refresh);
        KeyBindings.Add(_preferences.NoticesKey, Command.Toggle);
        KeyBindings.Add(_preferences.HelpKey, Command.Context);

        Initialized += (_, _) => _ = StartAsync();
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

    /// <summary>页面变化后重绘标题、正文与操作列表。</summary>
    private void OnPageChanged() => Render();

    private void Render()
    {
        PageNavigator navigator = _controller.Navigator;
        _breadcrumb.Text = PageLabels.TitleOf(navigator.Path.Title);
        IReadOnlyList<PageMenuItem> menu = navigator.Menu;
        bool chatMode = navigator.Chat is not null;
        _body.Visible = !chatMode;
        _menuFrame.Visible = !chatMode;
        _chat.Visible = chatMode;
        if (chatMode)
        {
            _chat.Show(navigator.Chat!, menu);
        }
        else
        {
            _body.Show(navigator.Rows, navigator.Table, navigator.Tree);
        }

        _menu.SetSource(new ObservableCollection<string>(menu.Select(item => item.Label)));
        if (menu.Count > 0)
        {
            _menu.SelectedItem = 0;
        }

        SetNeedsDraw();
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

        _ = ApplyAsync(menu[index]);
    }

    private void OnRowActivated(PageRow row) => _ = ActivateRowAsync(row);

    private void OnChatAction(PageRowAction action) =>
        _ = ActivateRowAsync(new PageRow(string.Empty, Tone.Normal, action));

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

    private async Task ActivateRowAsync(PageRow row)
    {
        BeginBusy();

        try
        {
            bool exit = await _controller.ActivateRowAsync(row, _lifetime.Token).ConfigureAwait(true);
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

    /// <summary>正文有行时聚焦正文，否则聚焦操作列表。</summary>
    private void FocusPrimary()
    {
        if (_controller.Navigator.Chat is not null)
        {
            _chat.FocusPrimary();

            return;
        }

        if (_controller.Navigator.Rows.Count > 0)
        {
            _body.FocusBody();
        }
        else
        {
            _menu.SetFocus();
        }
    }

    private async Task ApplyAsync(PageMenuItem item)
    {
        BeginBusy();

        try
        {
            bool exit = await _controller.ApplyAsync(item, _lifetime.Token).ConfigureAwait(true);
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

    /// <summary>通知区在显示与收起之间切换，正文与操作列表随之为底部让出或收回行数。</summary>
    private void ToggleNotice()
    {
        _notice.Visible = !_notice.Visible;
        Dim height = Dim.Fill(_notice.Visible ? PageLabels.BottomRowsOf(_noticeRows) : PageLabels.StatusRows);
        _body.Height = height;
        _menuFrame.Height = height;
        _chat.Height = height;
        SetNeedsLayout();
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
            _controller.Changed -= OnPageChanged;
            _body.RowActivated -= OnRowActivated;
            _chat.ActionInvoked -= OnChatAction;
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

    /// <summary>页面操作列表的宽度。</summary>
    public const int MenuWidth = 34;

    /// <summary>通知区的区块标题。</summary>
    public const string NoticeSection = "通知";

    /// <summary>页面操作列表的区块标题。</summary>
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

    /// <summary>页面标题的入口名前缀。</summary>
    public const string TitlePrefix = "Kuroe — ";

    /// <summary>页面的层级标题文案。</summary>
    /// <param name="path">按层次连接的页面路径。</param>
    public static string TitleOf(string path) => TitlePrefix + path;
}