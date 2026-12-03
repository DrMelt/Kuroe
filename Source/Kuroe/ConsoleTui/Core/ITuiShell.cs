using Kuroe.ConsoleTui.Ports;

namespace Kuroe.ConsoleTui;

/// <summary>全屏界面的生命周期：由会话构造，建立即初始化，运行顶层视图，释放即结束。实现内部不外泄界面库类型。</summary>
internal interface ITuiShell : IDisposable
{
    /// <summary>运行顶层视图，返回即界面结束。</summary>
    void Run();
}