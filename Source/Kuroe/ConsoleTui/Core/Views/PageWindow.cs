using Terminal.Gui.App;
using Terminal.Gui.ViewBase;
using Terminal.Gui.Views;
using ErrorOr;
using Kuroe.ConsoleTui.Diagnostics;
using Kuroe.ConsoleTui.Navigation;
using Kuroe.ConsoleTui.Notices;
using Kuroe.ConsoleTui.Ports;
using Kuroe.ConsoleTui.Presentation;

namespace Kuroe.ConsoleTui.Views;

/// <summary>页面容器：正文区首行是层级路径标题，末区首行是通知的区块标题，两档各按层级色调画出；
/// 正文与通知分区显示。逐轮循环交给 <see cref="PageLoop"/>，容器只负责重绘、集中报错与结束界面。
/// 页命令的处理与集中诊断出口在此构造后交给页面循环。</summary>
internal sealed class PageWindow : Window
{
    private readonly IApplication _application;
    private readonly PageLoop _loop;
    private readonly PageBodyView _body;
    private readonly DiagnosticsReport _diagnostics;

    /// <param name="application">界面应用实例。</param>
    /// <param name="content">页面内容来源。</param>
    /// <param name="interaction">交互端口。</param>
    /// <param name="delivery">等待型节点的交付端口。</param>
    /// <param name="actions">任务动作端口。</param>
    /// <param name="flows">流程模板目录的只读入口。</param>
    /// <param name="library">流程库的维护入口。</param>
    /// <param name="assistant">内置助手会话的端口。</param>
    /// <param name="catalog">模型与提供商目录的端口。</param>
    /// <param name="settings">生效配置的端口。</param>
    /// <param name="notices">通知队列，动作后与离开页面时冲刷。</param>
    /// <param name="output">上屏端口，用于集中报错与动作结果。</param>
    public PageWindow(
        IApplication application,
        IPageContent content,
        IInteractionPort interaction,
        IPendingDelivery delivery,
        ITaskActionPort actions,
        IFlowTemplates flows,
        IFlowLibraryPort library,
        IAssistantSessions assistant,
        ICatalogPort catalog,
        ISettingsPort settings,
        NoticeQueue notices,
        IOutputPort output)
    {
        _application = application;
        _diagnostics = new DiagnosticsReport(output);
        _loop = new PageLoop(
            content,
            interaction,
            notices,
            new TaskCommandRouter(
                delivery,
                actions,
                flows,
                library,
                interaction,
                _diagnostics,
                assistant,
                catalog,
                settings));
        _body = new PageBodyView
        {
            X = 0,
            Y = 0,
            Width = Dim.Fill(),
            Height = Dim.Fill(PageLabels.ReservedRows),
        };
        NoticeLogView log = new()
        {
            X = 0,
            Y = Pos.AnchorEnd(PageLabels.LogRows),
            Width = Dim.Fill(),
            Height = PageLabels.LogRows,
        };
        Sink = log.Append;
        Add(_body, log);
        Initialized += (_, _) => Begin();
    }

    /// <summary>通知写出的目标行，界面就绪后才接上。</summary>
    public Action<string, Tone> Sink { get; }

    /// <summary>页面循环抛出的异常，界面结束后由外壳交给启动器。</summary>
    public Exception? Failure { get; private set; }

    /// <summary>进入主菜单并逐轮给出菜单，直到退出。异常先集中报出并结束界面，不向外抛。</summary>
    private void Begin()
    {
        try
        {
            Run();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Failure = ex;
            _diagnostics.Reject([Error.Failure(TuiErrorCodes.Internal, ex.Message)]);
        }

        _application.RequestStop(this);
    }

    /// <summary>页面循环本体：读内容、给菜单、按动作推进。</summary>
    private void Run()
    {
        _loop.Start();
        Redraw();

        bool exit = false;
        while (!exit)
        {
            exit = _loop.Step(Redraw);
        }

        _loop.Drain();
    }

    /// <summary>整页重绘：标题取层级路径，正文取内容来源。</summary>
    private void Redraw()
    {
        _body.Show(PageLabels.TitleOf(_loop.Navigator.Path.Title), _loop.Navigator.Lines);
        SetNeedsDraw();
        _application.LayoutAndDraw();
    }
}

/// <summary>页面容器的固定行数与标题文案。</summary>
internal static class PageLabels
{
    /// <summary>正文区首行为页面标题占用的行数。</summary>
    public const int TitleRows = 1;

    /// <summary>通知区首行为区块标题占用的行数。</summary>
    public const int SectionRows = 1;

    /// <summary>通知区占用的行数：区块标题行加保留行数，离开页面后可见全部冲刷结果。</summary>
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