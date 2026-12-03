using Kuroe.ConsoleTui.Navigation;
using Kuroe.ConsoleTui.Ports;
using Kuroe.ConsoleTui.Presentation;
using Kuroe.Kernel.Execution.Shared.Notice;
using Kuroe.Kernel.Tasks.Persistence.Restoring.Shared;

namespace Kuroe.ConsoleTui.Tests;

/// <summary>会话替身：恢复报告、页面内容与通知由测试给出，释放时记进调用序列。</summary>
internal sealed class StubSession(Func<TaskLoadReport> report, List<string> calls) : ITuiSession
{
    public bool Restored { get; private set; }

    public bool Disposed { get; private set; }

    /// <inheritdoc/>
    public IPageContent Content { get; } = new StubPageContent();

    /// <inheritdoc/>
    public event Action<ExecutionNotice>? Notified;

    public TaskLoadReport Restore()
    {
        Restored = true;

        return report();
    }

    public ValueTask DisposeAsync()
    {
        Disposed = true;
        calls.Add("session");

        return ValueTask.CompletedTask;
    }

    /// <summary>模拟后台通知到达。</summary>
    public void Raise(ExecutionNotice notice) => Notified?.Invoke(notice);
}

/// <summary>页面内容替身：任何页面都给出同一行。</summary>
internal sealed class StubPageContent : IPageContent
{
    /// <summary>正文行文案。</summary>
    public const string Line = "页面内容替身。";

    /// <inheritdoc/>
    public IReadOnlyList<ContentLine> Read(PagePath path) => [new ContentLine(Line, Tone.Normal)];
}

/// <summary>界面替身：不接触真实终端，运行与释放都记进调用序列。</summary>
internal sealed class StubShell(List<string> calls) : ITuiShell
{
    public void Run() => calls.Add("shell");

    public void Dispose() => calls.Add("shell-disposed");
}