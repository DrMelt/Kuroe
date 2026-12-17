using Kuroe.Flow.Graph.Contract.StaticGraph;
using Kuroe.Flow.Control.Runtime.Engine;
using Kuroe.Flow.Control.Runtime.Graph;
using Kuroe.Flow.Record.Contract;
using Kuroe.Kernel.Presentation.Contract;
using Kuroe.Flow.Control.Runtime.Node;
using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.Flow.Graph.Contract.RuntimeGraph;
using Kuroe.Flow.Graph.Contract.RuntimeGraph.Execution;
using Kuroe.Flow.Graph.Contract.RuntimeGraph.Node;
using Kuroe.Flow.Graph.Contract.RuntimeGraph.PortContract;
using Kuroe.FlowDescription.Definition.Contract.Flow;
using Kuroe.FlowDescription.Definition.Contract.PortContract;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Flow.Control.Runtime.TaskModel;

/// <summary>任务快照的只读投影：按已实例化节点读出执行节点与容器的一刻状态。
/// 投影不实例化节点，未实例化的节点按默认待办报告。</summary>
internal sealed class TaskProjection(
    NodeGraph graph,
    NodeMaterializer materializer,
    StaticPortValues staticPorts)
{
    /// <summary>任务流程视图：步骤与分组来自执行节点与容器的当前状态，名称与说明来自流程模板。
    /// 表现段与模板视图同源，运行期另补容器发布、实例与恢复标记。</summary>
    public IFlowView View(FlowDefinition flow, IReadOnlyList<GraphExecutionSnapshot> executions)
    {
        Dictionary<NodePath, List<GraphExecutionSnapshot>> byNode = [];
        foreach (GraphExecutionSnapshot execution in executions)
        {
            if (!byNode.TryGetValue(execution.Input.Node, out List<GraphExecutionSnapshot>? values))
            {
                values = [];
                byNode[execution.Input.Node] = values;
            }

            values.Add(execution);
        }

        List<FlowStepView> steps = [.. graph.ExecutableNodes.Select(node => Step(node, byNode.GetValueOrDefault(node.Path) ?? []))];
        List<FlowGroupView> groups = [.. graph.Containers.Select(Group)];

        return new FlowView(
            flow.Name.Value,
            GraphFlowKind.Value,
            flow.Description,
            [.. graph.StartPorts.Select(Output)],
            steps,
            groups,
            new FlowImplementation(GraphFlowIdentity.Implementation),
            FlowPageShapes.Block,
            FlowProjectionSections.Of(steps, groups));
    }

    /// <summary>执行节点在快照里的一刻状态：节点自己给出，未实例化的节点按默认待办报告。阻塞节点的可恢复标记来自恢复计划缓存。</summary>
    private ExecutableStateSnapshot State(NodePath path) =>
        materializer.Find(path)?.Snapshot() ?? new ExecutableStateSnapshot(path, NodeState.Pending);

    private FlowStepView Step(ExecutableNode node, IReadOnlyList<GraphExecutionSnapshot> executions)
    {
        ExecutableStateSnapshot state = State(node.Path);
        InstanceId instance =
            materializer.Find(node.Path)?.Progress.Instance ?? InstanceId.Root;
        IPortTexts staticTexts = staticPorts.For(node, instance);
        IPortTexts constantTexts = staticPorts.ConstantsFor(node, instance);

        return new FlowStepView(
            node.Path.Value,
            node.Label.Value,
            node.Kind.Value,
            StateOf(state.State),
            [.. node.Inputs.Select(port => Input(port, staticTexts))],
            [.. node.Outputs.Select(port => Output(port, constantTexts))],
            [.. executions.Select(Execution)],
            LimitOf(node.Path) ?? node.MaxExecutions,
            node.Executor)
        {
            GroupPath = node.Path.Parent?.Value,
            ExecutionCount = materializer.Find(node.Path)?.Progress.Executions ?? 0,
            Instance = materializer.Find(node.Path)?.Progress.Instance.Text ?? "root",
            CanRestore = state.CanRestore,
            Block = state.Block?.Summary,
            Model = node.Type?.ModelPort is { } modelPort ? staticTexts.Text(modelPort) : null,
            Attributes =
            [
                .. (node.Type?.Attributes ?? []).Select(attribute => new FlowAttributeView(attribute.Name, attribute.Value)),
            ],
            SourceBindings = SourceBindings(node),
        };
    }

    /// <summary>步骤的来源绑定：按编译期的启动组分组，组内逐项给出目标输入与来源显示。</summary>
    private static IReadOnlyList<FlowSourceBinding> SourceBindings(ExecutableNode node) =>
    [
        .. node.Incoming
            .Where(binding => binding.TargetInput is not null)
            .GroupBy(binding => binding.Group)
            .Select(group => new FlowSourceBinding(
                [.. group.Select(binding => new FlowSourceLink(
                    binding.TargetInput!.Value.Value,
                    binding.Source.Display))])),
    ];

    /// <summary>容器在快照里的一刻状态：成员活动、输出与发布。成员状态只在已实例化成员上读，未实例化成员视为没有活动。</summary>
    private FlowGroupView Group(ContainerNode container)
    {
        NodeState state;
        int publicationCount;
        if (materializer.Find(container.Path) is RuntimeContainer runtime)
        {
            if (runtime.Canceled)
            {
                state = NodeState.Canceled;
            }
            else if (runtime.Released)
            {
                state = NodeState.Done;
            }
            else
            {
                state = ActivityState(container);
            }

            publicationCount = runtime.Progress.Executions;
        }
        else
        {
            state = ActivityState(container);
            publicationCount = 0;
        }

        return new FlowGroupView(
            container.Path.Value,
            container.Path.Label.Value,
            ChildPaths(container))
        {
            ParentGroupPath = container.Path.Parent?.Value,
            State = StateOf(state),
            Instance = (materializer.Find(container.Path) as RuntimeContainer)?.Progress.Instance.Text ?? "root",
            Instances = (materializer.Find(container.Path) as RuntimeContainer)?.Instances
                .Select(instance => instance.Id.Text).ToArray() ?? [],
            Outputs = [.. container.Outputs.Select(Output)],
            MaxExecutions = LimitOf(container.Path) ?? container.MaxExecutions,
            PublicationCount = publicationCount,
        };
    }

    private static FlowItemState StateOf(NodeState state) => state switch
    {
        NodeState.Running => FlowItemState.Running,
        NodeState.Blocked => FlowItemState.Blocked,
        NodeState.Done => FlowItemState.Done,
        NodeState.Canceled => FlowItemState.Canceled,
        _ => FlowItemState.Pending,
    };

    private static FlowPortView Input(InputPort port, IPortTexts staticTexts) => new(
        port.Name.Value,
        port.Type.Name,
        staticTexts.Text(port.Name) ?? port.Description ?? port.Default,
        !port.Optional);

    private static FlowPortView Output(Port port) => new(
        port.Name.Value,
        port.Type.Name,
        port.Description ?? port.Value,
        port.Trigger);

    private static FlowPortView Output(Port port, IPortTexts constantTexts) => new(
        port.Name.Value,
        port.Type.Name,
        constantTexts.Text(port.Name) ?? port.Description ?? port.Value,
        port.Trigger)
    {
        Constant = constantTexts.Text(port.Name) is not null,
    };

    private static FlowExecutionView Execution(GraphExecutionSnapshot execution) => new(
        execution.Id.Value,
        execution.State,
        execution.Progress,
        FlowExecutionOutputs.Of(execution.Output))
    {
        Round = execution.Input.ExecutionCount,
        Instance = execution.Input.Instance.Text,
        CreatedAt = execution.CreatedAt,
        StartedAt = execution.StartedAt,
        FinishedAt = execution.FinishedAt,
        Failures = execution.Failures,
        HasRestoreData = execution.HasRestoreData,
        ContinuedFrom = execution.ContinuedFrom?.Value,
    };

    /// <summary>方案给出的执行或发布次数上限，没有方案时为空。</summary>
    private int? LimitOf(NodePath path) => graph.PlanOf(path)?.MaxExecutions;

    /// <summary>容器的直接子节点路径，先根序。</summary>
    private static IReadOnlyList<string> ChildPaths(ContainerNode container) =>
        [.. container.Children.Select(child => child.Path.Value)];

    /// <summary>容器里已实例化成员的活动状态：有在跑或已产出即运行中，都没有即待办。</summary>
    private NodeState ActivityState(ContainerNode container) =>
        graph.ExecutablesIn(container.Path).Any(MemberActive) ? NodeState.Running : NodeState.Pending;

    /// <summary>成员执行节点是否有在跑的执行或已产出，未实例化的成员没有活动。</summary>
    private bool MemberActive(NodePath executable) =>
        materializer.Find(executable) is RuntimeExecutable node
            && (node.HasActive || node.Progress.Published);
}