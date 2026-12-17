using Kuroe.Flow.Record.Contract;
using Kuroe.Flow.Graph.Contract.Graph.Record;
using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.Kernel.Execution.Record.Contract;
using Kuroe.Kernel.TaskModel.Record.Contract;
using Kuroe.Flow.Graph.Contract.RuntimeGraph.Execution;
using Kuroe.Flow.Graph.Contract.RuntimeGraph.Node;
using Kuroe.Kernel.TaskModel.Contract;
using Kuroe.Kernel.Execution.Contract.ErrorModel;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.Record;
using Kuroe.Kernel.Execution.Contract.Report;

namespace Kuroe.Flow.TestSupport;

/// <summary>任务存档测试数据：一套完整的任务、节点与执行状态，供模型、编解码、存储与恢复契约测试共用。</summary>
public static class TaskRecordFixture
{
    /// <summary>固定的任务号。</summary>
    public const int DefaultTaskId = 7;

    /// <summary>创建一个带任务号的存档。</summary>
    public static TaskRecord Create(int taskId = DefaultTaskId)
    {
        TaskId id = new(taskId);
        NodePath plan = NodePath.Of("整体", "计划");
        NodePath read = NodePath.Of("整体", "读取");
        NodePath answer = NodePath.Of("整体", "回答");
        NodePath approve = NodePath.Of("整体", "审批");
        NodePath container = NodePath.Of("整体");

        FlowName flow = new("默认");
        PortName target = new("目标");

        return new TaskRecord(
            new TaskIdentity(id, "存档任务", At(3, 4, 5), At(3, 5, 6)),
            At(3, 5, 7),
            TaskLifecycle.Paused,
            Completed: false,
            [new ProcessRecordEntry(At(3, 5), ProcessRecordLevel.Information, "信息", "已暂停。")],
            new FlowRecord(
                new FlowIdentity(flow, GraphFlowKind.Value, "graph"),
                new GraphFlowDefinitionRecord(flow, """{"Nodes":[]}""", """{"Flows":[]}"""),
                new GraphFlowStateRecord(
                    new TaskStartSnapshot(
                        new StartInputs(target, "目标内容"),
                        new Dictionary<PortName, string> { [target] = "目标内容" }),
                    [
                        new ExecutableNodeRecord(
                            plan,
                            Common(
                                revision: 2,
                                lastInputGroup: 0,
                                rerunRequested: false,
                                activePublicationRevision: 2)),
                        new ExecutableNodeRecord(
                            read,
                            Common(
                                revision: 0,
                                lastInputGroup: null,
                                rerunRequested: false,
                                block: new NodeBlock("读取失败。", new ExecutionId(taskId * 10 + 2), At(3, 4, 22)),
                                rerunTargets: [read])),
                        new ExecutableNodeRecord(
                            answer,
                            Common(revision: 1, lastInputGroup: null, rerunRequested: false)),
                        new ExecutableNodeRecord(
                            approve,
                            Common(revision: 1, lastInputGroup: 0, rerunRequested: false)),
                        new ContainerNodeRecord(
                            container,
                            Common(revision: 1, lastInputGroup: null, rerunRequested: false),
                            []),
                    ],
                    [
                        new PortPublicationRecord(
                            plan,
                            new PortName("结论"),
                            1,
                            At(3, 4, 9),
                            true,
                            [new PublicationValueRecord(
                                new ContextSourceRecord(
                                    ContextSourceKind.Execution,
                                    new ExecutionId(taskId * 10 + 1),
                                    plan,
                                    new PortName("结论")),
                                "旧计划结果")]),
                        new PortPublicationRecord(
                            plan,
                            new PortName("结论"),
                            2,
                            At(3, 4, 13),
                            false,
                            [new PublicationValueRecord(
                                new ContextSourceRecord(
                                    ContextSourceKind.Execution,
                                    new ExecutionId(taskId * 10 + 1),
                                    plan,
                                    new PortName("结论")),
                                "计划结果")]),
                    ],
                    new FlowSeed(
                    [
                        new FlowStepPath([.. plan.Levels.Select(level => level.Value)]),
                        new FlowStepPath([.. read.Levels.Select(level => level.Value)]),
                    ]),
                    [new GraphExecutionInstanceRecord(new ExecutionId(taskId * 10 + 1), InstanceId.Root)])),
            [
                new ExecutionRecord(
                    new ExecutionId(taskId * 10 + 1),
                    GraphRecordSteps.Format(plan),
                    TestNodeCapabilities.Executor,
                    Kernel.Execution.Contract.State.ExecutionState.Succeeded,
                    At(3, 4, 10),
                    At(3, 4, 11),
                    At(3, 4, 12),
                    [],
                    new ExecutionUsageRecord(2, 0, new TokenUsageRecord(120, 30, 150, 80, 5), 90),
                    [
                        new ExecutionInputRecord(
                            new Kernel.Execution.Contract.PortContract.ExecutionPortName(target.Value),
                            GraphRecordSources.Write(new StartSource(target)),
                            "目标内容"),
                    ],
                    null,
                    null,
                    Report,
                    null),
                new ExecutionRecord(
                    new ExecutionId(taskId * 10 + 2),
                    GraphRecordSteps.Format(read),
                    TestNodeCapabilities.Executor,
                    Kernel.Execution.Contract.State.ExecutionState.Failed,
                    At(3, 4, 20),
                    At(3, 4, 21),
                    At(3, 4, 22),
                    [new ExecutionFailure("Test.Failure", "读取失败。")],
                    new ExecutionUsageRecord(0, 0, new TokenUsageRecord(null, null, null, null, null), null),
                    [],
                    null,
                    null,
                    Report,
                    null),
                new ExecutionRecord(
                    new ExecutionId(taskId * 10 + 3),
                    GraphRecordSteps.Format(answer),
                    TestNodeCapabilities.Executor,
                    Kernel.Execution.Contract.State.ExecutionState.Interrupted,
                    At(3, 4, 30),
                    At(3, 4, 31),
                    At(3, 4, 32),
                    [new ExecutionFailure(ExecutionErrorCodes.Interrupted, "任务已暂停。")],
                    new ExecutionUsageRecord(0, 0, new TokenUsageRecord(null, null, null, null, null), null),
                    [],
                    null,
                    null,
                    ExecutionReport.NotRecorded(TestNodeCapabilities.Executor),
                    null),
            ]);
    }

    /// <summary>固化执行记录使用的执行器报告：格式与负载都由测试给出，映射层不解释负载。</summary>
    private static ExecutionReport Report { get; } =
        new(TestNodeCapabilities.Executor, "flow.test.report.v1", """{"phase":"succeeded"}""");

    private static DateTimeOffset At(int hour, int minute, int second = 0) =>
        new(2026, 1, 2, hour, minute, second, TimeSpan.Zero);

    private static NodeCommonRecord Common(
        long revision,
        int? lastInputGroup,
        bool rerunRequested,
        long? activePublicationRevision = null,
        NodeBlock? block = null,
        IReadOnlyList<NodePath>? rerunTargets = null) =>
        new(
            revision,
            1,
            lastInputGroup,
            [new ConsumedRevisionRecord(NodePath.Of("Start"), null, 1)],
            activePublicationRevision,
            rerunRequested,
            InstanceId.Root,
            block,
            rerunTargets);
}
