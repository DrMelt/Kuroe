using Kuroe.Console.Presentation;
using Kuroe.Console.PortContract;

namespace Kuroe.Console.ViewComponent;

/// <summary>上屏实现的界面适配：行经界面线程投递到页面容器的消息区，界面未运行时直接丢弃，不与终端争用。</summary>
/// <param name="dispatcher">界面线程投递端口。</param>
/// <param name="sink">接收一行的出口，界面就绪后设置。</param>
internal sealed class OutputView(IUiDispatcher dispatcher) : IOutputPort
{
    private Action<string, Tone>? _sink;

    /// <summary>界面就绪后接上写出目标。</summary>
    public void Attach(Action<string, Tone> sink) => _sink = sink;

    /// <summary>界面释放前摘掉写出目标，之后到达的行直接丢弃。</summary>
    public void Detach() => _sink = null;

    /// <inheritdoc/>
    public void Line(string text, Tone tone)
    {
        Action<string, Tone>? sink = _sink;
        if (sink is null)
        {
            return;
        }

        dispatcher.Post(() => sink(text, tone));
    }
}