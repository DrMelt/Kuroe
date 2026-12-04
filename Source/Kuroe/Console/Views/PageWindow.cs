using Terminal.Gui.App;
using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;
using ErrorOr;
using Kuroe.Console.Diagnostics;
using Kuroe.Console.Navigation;
using Kuroe.Console.Notices;
using Kuroe.Console.Ports;
using Kuroe.Console.Presentation;

namespace Kuroe.Console.Views;

/// <summary>页面容器：正文区首行是层级路径标题，末区首行是通知的区块标题，两档各按层级色调画出；
/// 正文与通知分区显示。每一轮界面迭代推进一次页面循环，容器只负责重绘、集中报错与结束界面。
/// 页命令与集中诊断出口由外壳装配后交给页面容器。</summary>
internal sealed class PageWindow : Window
{
    private readonly IApplication _application;
    private readonly PageLoop _loop;
    private readonly PageBodyView _body;
    private readonly DiagnosticsReport _diagnostics;
    private readonly CancellationTokenSource _lifetime = new();
    private bool _started;
    private bool _busy;
    private bool _disposed;

    /// <param name="application">界面应用实例。</param>
    /// <param name="content">页面内容来源。</param>
    /// <param name="interaction">交互端口。</param>
    /// <param name="commands">页命令的执行端口。</param>
    /// <param name="notices">通知队列，每轮动作后冲刷一行。</param>
    /// <param name="diagnostics">集中诊断出口。</param>
    public PageWindow(
        IApplication application,
        IPageContent content,
        IInteractionPort interaction,
        IPageCommandPort commands,
        NoticeQueue notices,
        DiagnosticsReport diagnostics)
    {
        _application = application;
        _diagnostics = diagnostics;
        _loop = new PageLoop(content, interaction, notices, commands);
        _body = new PageBodyView
        {
            X = 0,
            Y = 0,
            Width = Dim.Fill(),
            Height = Dim.Fill(PageLabels.ReservedRows),
        };
        if (interaction is TuiInteractionPort tui)
        {
            tui.ScrollBody = lines =>
            {
                _body.ScrollBy(lines);
                _application.LayoutAndDraw();
            };
        }
        NoticeLogView log = new()
        {
            X = 0,
            Y = Pos.AnchorEnd(PageLabels.LogRows),
            Width = Dim.Fill(),
            Height = PageLabels.LogRows,
        };
        Sink = log.Append;
        Add(_body, log);
        _application.Iteration += OnIteration;
    }

    /// <summary>通知写出的目标行，界面就绪后才接上。</summary>
    public Action<string, Tone> Sink { get; }

    /// <summary>页面循环抛出的异常，界面结束后由外壳交给启动器。</summary>
    public Exception? Failure { get; private set; }

    /// <summary>只在页面容器为顶层时推进一轮，嵌套的菜单对话框不重复推进。</summary>
    private async void OnIteration(object? sender, EventArgs<IApplication?> args)
    {
        if (!ReferenceEquals(_application.TopRunnable, this))
        {
            return;
        }

        await TickAsync().ConfigureAwait(true);
    }

    /// <summary>推进一轮页面循环：首次读取内容，此后给菜单并处理动作；退出与异常都结束界面。</summary>
    private async Task TickAsync()
    {
        if (_busy || _disposed)
        {
            return;
        }

        _busy = true;

        try
        {
            if (!_started)
            {
                _started = true;
                await _loop.StartAsync(_lifetime.Token).ConfigureAwait(true);
                if (_disposed)
                {
                    return;
                }

                _loop.FlushPending();
                Redraw();
            }

            if (await _loop.StepAsync(Redraw, _lifetime.Token).ConfigureAwait(true) && !_disposed)
            {
                _application.RequestStop(this);
            }
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested)
        {
            // 界面释放会取消本轮读取，不再推进页面。
        }
        catch (Exception ex)
        {
            if (_disposed)
            {
                return;
            }

            Failure = ex;
            _diagnostics.Reject([Error.Failure(TuiErrorCodes.Internal, ex.Message)]);
            _application.RequestStop(this);
        }
        finally
        {
            _busy = false;
        }
    }

    /// <summary>整页重绘：标题取层级路径，正文取内容来源。</summary>
    private void Redraw()
    {
        _body.Show(PageLabels.TitleOf(_loop.Navigator.Path.Title), _loop.Navigator.Lines);
        SetNeedsDraw();
        _application.LayoutAndDraw();
    }

    /// <summary>释放前摘掉界面迭代订阅，避免应用释放时仍持有页面容器。</summary>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _disposed = true;
            _application.Iteration -= OnIteration;
            _lifetime.Cancel();
            _lifetime.Dispose();
        }

        base.Dispose(disposing);
    }
}

/// <summary>页面容器的固定行数与标题文案。</summary>
internal static class PageLabels
{
    /// <summary>正文区首行为页面标题占用的行数。</summary>
    public const int TitleRows = 1;

    /// <summary>通知区首行为区块标题占用的行数。</summary>
    public const int SectionRows = 1;

    /// <summary>通知区占用的行数：区块标题行加保留行数。</summary>
    public const int LogRows = SectionRows + NoticeLogView.Capacity;

    /// <summary>正文区为通知区预留的行数。</summary>
    public const int ReservedRows = LogRows;

    /// <summary>通知区的区块标题。</summary>
    public const string NoticeSection = "通知";

    /// <summary>页面标题的入口名前缀。</summary>
    public const string TitlePrefix = "Kuroe — ";

    /// <summary>页面的层级标题文案。</summary>
    /// <param name="path">按层次连接的页面路径。</param>
    public static string TitleOf(string path) => TitlePrefix + path;
}