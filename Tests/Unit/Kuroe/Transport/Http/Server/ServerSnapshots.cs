using Kuroe.Application.Contract;
using Kuroe.Application.Model;

namespace Kuroe.Transport.Http.Server.Tests;

/// <summary>任务、执行、流程与会话视图替身：只给用例关心的字段，其余取固定值。</summary>
public static class ServerSnapshots
{
    /// <summary>用例固定的时刻。</summary>
    public static readonly DateTimeOffset Created = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    /// <summary>用例固定的执行器身份。</summary>
    public static readonly ExecutorIdentity Executor = new("server.test.executor");

    /// <summary>用例固定的流程实现标识。</summary>
    public static readonly FlowImplementation Implementation = new("graph");

    /// <summary>不带步骤的流程视图。</summary>
    public static FlowView View() => View([]);

    /// <summary>按给定步骤装配流程视图。</summary>
    public static FlowView View(IReadOnlyList<FlowStepView> steps) =>
        new("默认", "graph", null, [], steps, [], Implementation);

    /// <summary>任务列表概要。</summary>
    public static TaskSummary Summary(int id = 1) =>
        new(
            new TaskId(id),
            "示例任务",
            "默认",
            TaskState.Running,
            0,
            0,
            0,
            0,
            Created,
            Created);

    /// <summary>任务快照。</summary>
    public static TaskSnapshot Task(int id = 1) =>
        new(
            new TaskId(id),
            "示例任务",
            new StartInputs([new StartInput(new PortName("目标"), "做点事")]),
            View(),
            TaskState.Running,
            0,
            [],
            Created,
            Created)
        {
            Executions = [Execution(7)],
            Pending = [new PendingStepView("节点甲", PendingStepKind.Input, "要什么")],
            StartTexts = new FlowTexts(new Dictionary<PortName, string> { [new PortName("目标")] = "做点事" }),
        };

    /// <summary>一次执行。</summary>
    public static ExecutionSnapshot Execution(int id = 7, ExecutionState state = ExecutionState.Running) =>
        new(
            new ExecutionId(id),
            new ExecutionRequest(
                new ExecutionOwnerId("root"),
                new ExecutionStepId("节点甲"),
                Executor,
                [],
                [new ExecutionInputValue(new PortName("目标"), "做点事", null)],
                []),
            state,
            string.Empty,
            Created,
            Created,
            state.IsSettled() ? Created.AddMinutes(1) : null,
            [],
            ExecutionUsage.None,
            ExecutionOutputState.Empty,
            ExecutionReportView.Failed([]),
            null);

    /// <summary>一个流程模板。</summary>
    public static FlowTemplateView Template(string name = "默认") =>
        new(name, "示例流程", [], [], [], Implementation);

    /// <summary>一个助手会话视图。</summary>
    public static SessionView Session(TaskId? id = null, string title = "示例会话", bool busy = false) =>
        new(
            id ?? new TaskId(1),
            title,
            "示例模型",
            "zh-CN",
            "read",
            "只读",
            "GetLocalTime\nKuroeInfo\nfile/read\nsource\ngit/read\ndotnet/read",
            TaskState.Running,
            busy,
            1,
            Created,
            Created.AddMinutes(1));

    /// <summary>一份空的任务加载报告。</summary>
    public static TaskLoadReport EmptyReport() => new([], [], []);
}
