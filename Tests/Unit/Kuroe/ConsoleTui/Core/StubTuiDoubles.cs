using Kuroe.Kernel.Tasks.Persistence.Restoring.Shared;

namespace Kuroe.ConsoleTui.Tests;

/// <summary>会话替身：恢复报告由测试给出，释放时记进调用序列。</summary>
internal sealed class StubSession(Func<TaskLoadReport> report, List<string> calls) : ITuiSession
{
    public bool Restored { get; private set; }

    public bool Disposed { get; private set; }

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
}

/// <summary>界面替身：不接触真实终端，运行与释放都记进调用序列。</summary>
internal sealed class StubShell(List<string> calls) : ITuiShell
{
    public void Run() => calls.Add("shell");

    public void Dispose() => calls.Add("shell-disposed");
}