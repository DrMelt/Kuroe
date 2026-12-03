using Terminal.Gui.App;
using Terminal.Gui.Views;
using Terminal.Gui.ViewBase;

namespace Kuroe.ConsoleTui;

/// <summary>全屏界面的真实实现：建立 Terminal.Gui 实例并初始化，运行顶层视图后释放。
/// 顶层视图按占位处理，页面内容由后续拆分项填充，生命周期在这里完整跑通。</summary>
internal sealed class TerminalGuiShell : ITuiShell
{
    private readonly IApplication _application;
    private readonly Window _root;

    public TerminalGuiShell()
    {
        _application = Application.Create().Init();
        _root = new Window
        {
            Title = "Kuroe",
            Width = Dim.Fill(),
            Height = Dim.Fill(),
        };
        _root.Add(new Label
        {
            Text = "Kuroe 全屏交互终端。按 Esc 退出，页面内容在后续拆分项接入。",
            X = 1,
            Y = 1,
        });
    }

    /// <summary>运行顶层视图，返回即界面结束。</summary>
    public void Run() => _application.Run(_root);

    /// <summary>先释放顶层视图，再释放应用实例。</summary>
    public void Dispose()
    {
        _root.Dispose();
        _application.Dispose();
    }
}