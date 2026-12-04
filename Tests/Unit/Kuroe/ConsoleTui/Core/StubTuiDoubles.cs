using ErrorOr;
using Kuroe.ConsoleTui.Navigation;
using Kuroe.ConsoleTui.Ports;
using Kuroe.ConsoleTui.Presentation;
using Kuroe.Kernel.Execution.Shared.Notice;
using Kuroe.Kernel.Execution.Shared.State;
using Kuroe.Kernel.Presentation.Shared;
using Kuroe.Kernel.Tasks.Persistence.Restoring.Shared;
using Kuroe.Kernel.Tasks.Presentation.Shared;
using Kuroe.Kernel.Tasks.Shared;

namespace Kuroe.ConsoleTui.Tests;

/// <summary>会话替身：恢复报告、页面内容、交付端口、任务动作、流程模板与启动摘要由测试给出，释放时记进调用序列。</summary>
internal sealed class StubSession(Func<TaskLoadReport> report, List<string> calls) : ITuiSession
{
    public bool Restored { get; private set; }

    public bool Disposed { get; private set; }

    /// <inheritdoc/>
    public IPageContent Content { get; } = new StubPageContent();

    /// <inheritdoc/>
    public IPendingDelivery Delivery { get; } = new StubPendingDelivery();

    /// <inheritdoc/>
    public ITaskActionPort Actions { get; } = new StubTaskActions();

    /// <inheritdoc/>
    public IFlowTemplates Flows { get; } = new StubFlowTemplates();

    /// <inheritdoc/>
    public StartupSummary Summary { get; } = new("示例模型", 1, 1, 1, 1);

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

/// <summary>页面内容替身：任何页面都给出同一行，没有命令也没有快照。</summary>
internal sealed class StubPageContent : IPageContent
{
    /// <summary>正文行文案。</summary>
    public const string Line = "页面内容替身。";

    /// <inheritdoc/>
    public PageView Read(PagePath path) => PageView.Text([new ContentLine(Line, Tone.Normal)]);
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

/// <summary>任务动作端口替身：记下每次动作，按用例给出的结果返回，没有给出即动作成立。</summary>
internal sealed class StubTaskActions : ITaskActionPort
{
    /// <summary>动作调用，按调用顺序。</summary>
    public List<string> Calls { get; } = [];

    /// <summary>提交时收到的开始输入。</summary>
    public StartInputs? SubmittedInputs { get; private set; }

    /// <summary>提交时收到的流程模板。</summary>
    public FlowTemplateView? SubmittedFlow { get; private set; }

    /// <summary>改标题时收到的新标题。</summary>
    public string? RenamedTitle { get; private set; }

    /// <summary>清理时返回的任务数。</summary>
    public int ClearedCount { get; set; }

    /// <summary>动作返回的错误集合，没有给出即动作成立。</summary>
    public Queue<IReadOnlyList<Error>> Results { get; } = new();

    /// <inheritdoc/>
    public ErrorOr<TaskSnapshot> Submit(FlowTemplateView flow, StartInputs inputs)
    {
        Calls.Add("submit");
        SubmittedFlow = flow;
        SubmittedInputs = inputs;
        IReadOnlyList<Error> errors = Next();

        return errors.Count > 0 ? [.. errors] : TaskSnapshots.Settled(1);
    }

    /// <inheritdoc/>
    public ErrorOr<Success> Pause(TaskId task) => Record("pause");

    /// <inheritdoc/>
    public ErrorOr<Success> Resume(TaskId task) => Record("resume");

    /// <inheritdoc/>
    public ErrorOr<Success> Rerun(TaskId task) => Record("rerun");

    /// <inheritdoc/>
    public ErrorOr<Success> StopTask(TaskId task) => Record("stopTask");

    /// <inheritdoc/>
    public ErrorOr<Success> Rename(TaskId task, string title)
    {
        RenamedTitle = title;

        return Record("rename");
    }

    /// <inheritdoc/>
    public ErrorOr<IReadOnlyList<TaskId>> ClearSettled()
    {
        Calls.Add("clear");
        IReadOnlyList<Error> errors = Next();
        if (errors.Count > 0)
        {
            return [.. errors];
        }

        return new List<TaskId>([.. Enumerable.Range(1, ClearedCount).Select(index => new TaskId(index))]);
    }

    /// <inheritdoc/>
    public ErrorOr<Success> StopExecution(Kernel.Execution.Shared.Identity.ExecutionId execution) =>
        Record("stopExecution");

    /// <summary>记下一次动作，按用例给出的结果返回。</summary>
    private ErrorOr<Success> Record(string name)
    {
        Calls.Add(name);
        IReadOnlyList<Error> errors = Next();

        return errors.Count > 0 ? [.. errors] : Result.Success;
    }

    /// <summary>取下一次动作的错误集合，没有给出即动作成立。</summary>
    private IReadOnlyList<Error> Next() =>
        Results.TryDequeue(out IReadOnlyList<Error>? errors) ? errors : [];
}

/// <summary>流程模板目录替身：按用例给出的模板集合返回。</summary>
internal sealed class StubFlowTemplates(params FlowTemplateView[] templates) : IFlowTemplates
{
    /// <inheritdoc/>
    public IReadOnlyList<FlowTemplateView> All() => templates;
}

/// <summary>页命令替身：记下每次执行的页面路径、命令标识与快照，按用例给出的动作改页面内容。</summary>
internal sealed class RecordingCommands : IPageCommandPort
{
    /// <summary>执行过的命令，按执行顺序。</summary>
    public List<Call> Calls { get; } = [];

    /// <summary>执行后要做的动作，供用例模拟命令交付后页面内容的变化。</summary>
    public Action? After { get; set; }

    /// <inheritdoc/>
    public void Execute(
        PagePath page,
        PageCommandKind command,
        TaskSnapshot? task,
        ExecutionSnapshot? execution)
    {
        Calls.Add(new Call(page, command, task, execution));
        After?.Invoke();
    }

    /// <summary>一次命令调用的参数。</summary>
    /// <param name="Page">命令所在页面路径。</param>
    /// <param name="Command">命令标识。</param>
    /// <param name="Task">该页展示的任务快照。</param>
    /// <param name="Execution">该页展示的执行快照。</param>
    public sealed record Call(
        PagePath Page,
        PageCommandKind Command,
        TaskSnapshot? Task,
        ExecutionSnapshot? Execution);
}

/// <summary>界面替身：不接触真实终端，运行与释放都记进调用序列。</summary>
internal sealed class StubShell(List<string> calls) : ITuiShell
{
    public void Run() => calls.Add("shell");

    public void Dispose() => calls.Add("shell-disposed");
}