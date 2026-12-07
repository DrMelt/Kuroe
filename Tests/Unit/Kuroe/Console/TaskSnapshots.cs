using Kuroe.Kernel.Execution.Shared.Contract;
using Kuroe.Kernel.Execution.Shared.Identity;
using Kuroe.Kernel.Execution.Shared.Report;
using Kuroe.Kernel.Execution.Shared.Request;
using Kuroe.Kernel.Execution.Shared.State;
using Kuroe.Kernel.Execution.Shared.Usage;
using Kuroe.Kernel.Presentation.Shared;
using Kuroe.Kernel.Tasks.Presentation.Shared;
using Kuroe.Kernel.Tasks.Shared;

namespace Kuroe.Console.Tests;

/// <summary>任务与执行快照替身：只给用例关心的字段，其余取固定值，待处理项与步骤由用例逐个给出。</summary>
internal static class TaskSnapshots
{
    /// <summary>用例固定的创建时刻。</summary>
    public static readonly DateTimeOffset Created = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    /// <summary>用例固定的执行器身份。</summary>
    public static readonly ExecutorIdentity Executor = new("console.test.executor");

    /// <summary>用例固定的流程实现标识。</summary>
    public static readonly FlowImplementation Implementation = new("graph");

    /// <summary>不带步骤的流程视图。</summary>
    public static FlowView View()
    {
        return View([]);
    }

    /// <summary>按给定步骤装配流程视图，块页面形态，没有表现段。</summary>
    /// <param name="steps">流程步骤。</param>
    public static FlowView View(IReadOnlyList<FlowStepView> steps)
    {
        return new FlowView(
            "默认",
            "Graph",
            null,
            [],
            steps,
            [],
            Implementation,
            FlowPageShapes.Block,
            []);
    }

    /// <summary>带待处理项的任务快照。</summary>
    /// <param name="id">任务号的固定值。</param>
    /// <param name="pending">此刻等待外部输入的步骤。</param>
    public static TaskSnapshot Waiting(int id, params PendingStepView[] pending) =>
        Build(id) with { Pending = pending };

    /// <summary>没有待处理项的任务快照。</summary>
    /// <param name="id">任务号的固定值。</param>
    public static TaskSnapshot Settled(int id) => Build(id);

    /// <summary>按给定状态、步骤与执行改写的任务快照。</summary>
    /// <param name="id">任务号的固定值。</param>
    /// <param name="state">任务状态。</param>
    /// <param name="steps">流程步骤。</param>
    /// <param name="executions">任务下的执行快照。</param>
    public static TaskSnapshot With(
        int id,
        TaskState state,
        IReadOnlyList<FlowStepView>? steps = null,
        IReadOnlyList<ExecutionSnapshot>? executions = null) =>
        Build(id) with
        {
            State = state,
            View = View(steps ?? []),
            Executions = executions ?? [],
        };

    /// <summary>一个流程步骤：路径、标签、状态与执行列表。</summary>
    /// <param name="path">步骤路径。</param>
    /// <param name="state">步骤状态。</param>
    /// <param name="executions">该步骤上的执行。</param>
    public static FlowStepView Step(
        string path,
        FlowItemState state,
        params FlowExecutionView[] executions) =>
        new(path, path, "Llm", state, [], [], executions, FlowStepView.DefaultMaxExecutions, Executor);

    /// <summary>一个被阻塞的步骤，可恢复与否由用例给出。</summary>
    /// <param name="path">步骤路径。</param>
    /// <param name="canRestore">是否可恢复。</param>
    public static FlowStepView Blocked(string path, bool canRestore = false) =>
        Step(path, FlowItemState.Blocked) with { Block = "上游失败", CanRestore = canRestore };

    /// <summary>展示用的一次执行。</summary>
    /// <param name="id">执行号。</param>
    /// <param name="state">执行状态。</param>
    public static FlowExecutionView Execution(int id, ExecutionState state) =>
        new(id, state, null, []) { Round = 1, CreatedAt = Created, StartedAt = Created };

    /// <summary>一个执行快照：请求、状态与用量固定，输入取值与端口由用例给出。</summary>
    /// <param name="id">执行号。</param>
    /// <param name="state">执行状态。</param>
    /// <param name="inputs">输入取值。</param>
    /// <param name="outputs">执行端口。</param>
    public static ExecutionSnapshot Snapshot(
        int id,
        ExecutionState state = ExecutionState.Running,
        IReadOnlyList<Kernel.Execution.Shared.Ports.ExecutionInputValue>? inputs = null,
        IReadOnlyList<Kernel.Execution.Shared.Ports.ExecutionOutputPort>? outputs = null) =>
        new(
            new ExecutionId(id),
            new ExecutionRequest(
                new ExecutionOwnerId("root"),
                new ExecutionStepId("节点甲"),
                Executor,
                [],
                inputs ?? [],
                outputs ?? []),
            state,
            string.Empty,
            Created,
            state == ExecutionState.Queued ? null : Created,
            state.IsSettled() ? Created.AddMinutes(1) : null,
            [],
            [],
            ExecutionUsage.None,
            null,
            ExecutionContract.Empty,
            null,
            ExecutionReport.NotRecorded(Executor),
            null);

    /// <summary>一个开始端口。</summary>
    /// <param name="name">端口名。</param>
    /// <param name="kind">输入来源。</param>
    /// <param name="defaultValue">默认值。</param>
    public static FlowStartPortView Port(string name, FlowStartKind kind, string? defaultValue = null) =>
        new(name, "Text", null, defaultValue, null, kind, null);

    /// <summary>一个带实现的流程模板。</summary>
    /// <param name="startPorts">开始端口。</param>
    public static FlowTemplateView Template(params FlowStartPortView[] startPorts)
    {
        return new(
            "默认",
            null,
            startPorts,
            [],
            [],
            Implementation,
            FlowPageShapes.Block,
            []);
    }

    private static TaskSnapshot Build(int id) => new(
        new TaskId(id),
        "示例任务",
        new StartInputs([]),
        View(),
        TaskState.Running,
        0,
        [],
        0,
        Created,
        Created);
}