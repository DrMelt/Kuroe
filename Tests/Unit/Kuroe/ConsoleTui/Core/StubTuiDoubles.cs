using ErrorOr;
using Kuroe.ConsoleTui.Navigation;
using Kuroe.ConsoleTui.Ports;
using Kuroe.ConsoleTui.Presentation;
using Kuroe.Kernel.Execution.Shared.Notice;
using Kuroe.Kernel.Tasks.Persistence.Restoring.Shared;
using Kuroe.Kernel.Tasks.Presentation.Shared;
using Kuroe.Kernel.Tasks.Shared;

namespace Kuroe.ConsoleTui.Tests;

/// <summary>会话替身：恢复报告、页面内容、交付端口与通知由测试给出，释放时记进调用序列。</summary>
internal sealed class StubSession(Func<TaskLoadReport> report, List<string> calls) : ITuiSession
{
    public bool Restored { get; private set; }

    public bool Disposed { get; private set; }

    /// <inheritdoc/>
    public IPageContent Content { get; } = new StubPageContent();

    /// <inheritdoc/>
    public IPendingDelivery Delivery { get; } = new StubPendingDelivery();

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

/// <summary>页面内容替身：任何页面都给出同一行，没有命令也没有任务快照。</summary>
internal sealed class StubPageContent : IPageContent
{
    /// <summary>正文行文案。</summary>
    public const string Line = "页面内容替身。";

    /// <inheritdoc/>
    public PageView Read(PagePath path) =>
        PageView.Text([new ContentLine(Line, Tone.Normal)]);
}

/// <summary>交付端口替身：记下每次交付的参数，按用例给出的错误集合返回，没有给出即交付成立。</summary>
internal sealed class StubPendingDelivery : IPendingDelivery
{
    /// <summary>交付调用，按调用顺序。</summary>
    public List<Delivery> Calls { get; } = [];

    /// <summary>每次交付返回的错误集合，用完即按交付成立处理。</summary>
    public Queue<IReadOnlyList<Error>> Results { get; } = new();

    /// <inheritdoc/>
    public IReadOnlyList<Error> Answer(TaskId task, string nodePath, string answer)
    {
        Calls.Add(new Delivery("answer", task, nodePath, answer));

        return Next();
    }

    /// <inheritdoc/>
    public IReadOnlyList<Error> Approve(TaskId task)
    {
        Calls.Add(new Delivery("approve", task, null, null));

        return Next();
    }

    /// <summary>取下一次交付的错误集合，没有给出即交付成立。</summary>
    private IReadOnlyList<Error> Next() =>
        Results.TryDequeue(out IReadOnlyList<Error>? errors) ? errors : [];

    /// <summary>一次交付调用的参数。</summary>
    /// <param name="Kind">交付种类：回答或批准。</param>
    /// <param name="Task">任务号。</param>
    /// <param name="NodePath">被回答的节点路径，批准时为空。</param>
    /// <param name="Answer">回答内容，批准时为空。</param>
    public sealed record Delivery(string Kind, TaskId Task, string? NodePath, string? Answer);
}

/// <summary>页命令替身：记下每次执行的页面路径、命令标识与任务快照，按用例给出的动作改页面内容。</summary>
internal sealed class RecordingCommands : IPageCommandPort
{
    /// <summary>执行过的命令，按执行顺序。</summary>
    public List<(PagePath Page, PageCommandKind Command, TaskSnapshot? Task)> Calls { get; } = [];

    /// <summary>执行后要做的动作，供用例模拟命令交付后页面内容的变化。</summary>
    public Action? After { get; set; }

    /// <inheritdoc/>
    public void Execute(PagePath page, PageCommandKind command, TaskSnapshot? task)
    {
        Calls.Add((page, command, task));
        After?.Invoke();
    }
}

/// <summary>界面替身：不接触真实终端，运行与释放都记进调用序列。</summary>
internal sealed class StubShell(List<string> calls) : ITuiShell
{
    public void Run() => calls.Add("shell");

    public void Dispose() => calls.Add("shell-disposed");
}