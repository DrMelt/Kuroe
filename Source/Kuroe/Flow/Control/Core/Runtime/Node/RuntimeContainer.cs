using Kuroe.Flow.Graph.Contract.StaticGraph;
using Kuroe.Flow.Graph.Contract.Graph.Record;
using Kuroe.Flow.Graph.Contract.RuntimeGraph;
using Kuroe.Flow.Graph.Contract.RuntimeGraph.Execution;
using Kuroe.Flow.Graph.Contract.RuntimeGraph.Node;

using Kuroe.FlowDescription.Definition.Contract.PortContract;
using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.Flow.Graph.Contract.Runtime.Node;
using Kuroe.Kernel.Control.Contract;
using Kuroe.Kernel.TaskModel.Contract;
namespace Kuroe.Flow.Control.Runtime.Node;
/// <summary>一个容器在任务内的运行时对象：容器定义与最近一次发布。容器不派发执行器，按统一节点方案随发布来源、发布触发与门控输入推进，每次发布计一次执行。
/// 状态查询只读已实例化节点，不创建节点：未实例化的成员视为没有产出。
/// 读写都要求持有 <see cref="ITaskFlowContext.Gate"/>。</summary>
internal sealed class RuntimeContainer(
    ContainerNode container,
    INodeContext context,
    TimeProvider time) : RuntimeNode(container, time)
{
    /// <summary>提交时锁定的容器定义，不可变。</summary>
    public ContainerNode Container { get; } = container;

    private readonly TimeProvider _time = time;

    /// <summary>已实例化的直接子节点运行时对象。层级由容器自己持有，寻址从根逐段下钻。</summary>
    private readonly List<NodeRuntime> _children = [];

    /// <summary>已建立的容器实例记录，按建立顺序。</summary>
    private readonly List<ContainerInstance> _instances = [];

    private InstanceId? _currentInstance;

    private List<NodePath> _pendingNotifications = [];

    private bool _canceled;

    /// <summary>已建立的容器实例记录，按建立顺序。</summary>
    public IReadOnlyList<ContainerInstance> Instances => _instances;

    /// <summary>已实例化的直接子节点，按登记顺序。</summary>
    public IReadOnlyList<NodeRuntime> Children => _children;

    /// <summary>取走本次新实例需要评估的后代路径。</summary>
    public IReadOnlyList<NodePath> TakeInstanceNotifications()
    {
        IReadOnlyList<NodePath> notifications = _pendingNotifications;
        _pendingNotifications = [];
        return notifications;
    }

    /// <summary>登记一个直接子节点的运行时对象。晚物化节点直接进入当前实例记录。</summary>
    public void Add(NodeRuntime child)
    {
        _children.Add(child);
        InstanceId instance = _currentInstance ?? Progress.Instance;
        if (child.Progress.Instance != instance)
        {
            child.SwitchProgress(new InputProgress(_time, instance));
        }

        if (_instances.LastOrDefault(record => record.Id == instance) is { } current)
        {
            Dictionary<NodePath, InputProgress> nodes = new(current.Nodes)
            {
                [child.Path] = child.Progress
            };
            _instances[_instances.IndexOf(current)] = current with { Nodes = nodes };
        }
    }

    /// <summary>切换到指定实例记录，同时更新新物化子节点的实例归属。</summary>
    public override void SwitchProgress(InputProgress progress)
    {
        base.SwitchProgress(progress);
        _currentInstance = progress.Instance;
    }

    /// <summary>内容齐备：取消或任一内容来源未放行时不齐备。门控输入不参与已发布内容的可消费性。</summary>
    public bool ContentReady =>
        !_canceled
        && context.Plan(Path) is { } plan
        && plan.ContentBindings.All(binding => context.Source(binding.Source).Released);

    /// <summary>产出可消费：内容齐备。</summary>
    protected override bool Consumable => ContentReady;

    /// <summary>随任务取消。</summary>
    public override bool Canceled => _canceled;

    /// <summary>容器的一次执行：发布当前输出来源内容并捕获触发位。就绪与启动组消费由统一节点评估完成。</summary>
    public override void Activate(INodeContext context, INodeInputs inputs)
    {
        if (!ContentReady)
        {
            return;
        }

        Progress.Started();
        Progress.Publish(CreatePublication(Progress.NextRevision()));
    }

    /// <summary>外部 Trigger 门控有新版本时建立子实例，并把整棵子树切换到新实例记录。门控同时记为已消费。</summary>
    public bool BeginInstance(INodeContext context)
    {
        if (!HasNewTrigger(context))
        {
            return false;
        }

        // 实例切换允许旧执行继续收口，旧记录按实例保留。
        InstanceId id = Progress.Instance.Child(Path, _instances.Count + 1);
        _currentInstance = id;
        MaterializeChildren(context);
        Dictionary<NodePath, InputProgress> nodes = [];
        _pendingNotifications = [];
        foreach (NodeRuntime child in _children)
        {
            SwitchInstance(child, id, nodes, _pendingNotifications);
        }

        _instances.Add(new ContainerInstance(id, nodes, CaptureInputTexts(context)));
        if (Container.InputBindings is { } bindings)
        {
            InputGroup gates = new([.. bindings.Values.Where(binding => binding.Role == BindingRole.Gate)]);
            Progress.Consume(gates, context);
        }

        return true;
    }

    /// <summary>实例建立时取定 Constant 转发输入的文本。</summary>
    private Dictionary<PortName, string> CaptureInputTexts(INodeContext context)
    {
        Dictionary<PortName, string> texts = [];
        foreach ((PortName port, InputBinding binding) in Container.InputBindings ?? new Dictionary<PortName, InputBinding>())
        {
            if (!Container.Forwarding.TryGetValue(port, out ForwardMode mode) || mode != ForwardMode.Constant)
            {
                continue;
            }

            if (ContextValues.Join(context.StaticValues(binding.Source)) is { } text)
            {
                texts[port] = text;
            }
        }

        return texts;
    }

    /// <summary>外部 Trigger 绑定是否有未消费的新版本。</summary>
    private bool HasNewTrigger(INodeContext context)
    {
        if (Container.InputBindings is not { } bindings)
        {
            return false;
        }

        foreach (InputBinding binding in bindings.Values.Where(binding => binding.Role == BindingRole.Gate))
        {
            var source = context.Source(binding.Source);
            if (source.Released && source.Revision > Progress.ConsumedRevision(binding.Key()))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>物化容器的全部子节点，子容器同时物化自己的子节点。</summary>
    private void MaterializeChildren(INodeContext context)
    {
        foreach (GraphNode child in Container.Children)
        {
            NodeRuntime runtime = context.Runtime(child.Path);
            if (!_children.Contains(runtime))
            {
                Add(runtime);
            }

            if (runtime is RuntimeContainer nested)
            {
                nested.MaterializeChildren(context);
            }
        }
    }

    /// <summary>把节点及其后代切换到指定实例记录。已属于该实例的进展直接沿用，旧记录由父实例记录保留。</summary>
    private void SwitchInstance(
        NodeRuntime node,
        InstanceId id,
        Dictionary<NodePath, InputProgress> nodes,
        List<NodePath> notify)
    {
        InputProgress progress = node.Progress.Instance == id ? node.Progress : new InputProgress(_time, id);
        nodes[node.Path] = progress;
        node.SwitchProgress(progress);
        notify.Add(node.Path);
        if (node is RuntimeContainer nested)
        {
            foreach (NodeRuntime child in nested._children)
            {
                nested.SwitchInstance(child, id, nodes, notify);
            }
        }
    }

    /// <summary>一个容器实例：标识、子树节点记录与 Constant 转发输入文本。</summary>
    public sealed record ContainerInstance(
        InstanceId Id,
        IReadOnlyDictionary<NodePath, InputProgress> Nodes,
        IReadOnlyDictionary<PortName, string> InputTexts);

    /// <summary>随任务进入取消态。</summary>
    public override void Cancel() => _canceled = true;

    /// <summary>捕获容器的进展与发布。内容是否齐备由方案中的内容来源推导。</summary>
    public override NodeRecord? CaptureRecord() =>
        new ContainerNodeRecord(
            Path,
            CaptureProgress(),
            [.. _instances.Select(instance => new ContainerInstanceRecord(
                instance.Id,
                [.. instance.Nodes.Select(node => new InstanceNodeRecord(
                    node.Key,
                    InputProgressRecords.Capture(node.Value),
                    PortPublicationRecords.Capture(node.Key, node.Value.History)))],
                instance.InputTexts))],
            _currentInstance);

    /// <summary>从存档恢复容器的进展与发布。</summary>
    public override void RestoreRecord(NodeRecord record, INodeRestoreContext context)
    {
        if (record is not ContainerNodeRecord state)
        {
            throw new ArgumentException($"容器 {Path} 收到 {record.GetType().Name} 记录。", nameof(record));
        }

        RestoreProgress(state.Common);
        _currentInstance = state.CurrentInstance;
        _instances.Clear();
        foreach (ContainerInstanceRecord instance in state.Instances)
        {
            Dictionary<NodePath, InputProgress> nodes = [];
            foreach (InstanceNodeRecord node in instance.Nodes)
            {
                InputProgress progress = new(_time, instance.Id);
                InputProgressRecords.RestorePorts(progress, node.Ports);
                InputProgressRecords.Restore(progress, node.Common);
                nodes[node.Path] = progress;
            }

            _instances.Add(new ContainerInstance(instance.Id, nodes, instance.InputTexts));
        }
    }

    /// <summary>按输出绑定找到成员来源。常量输出不进入发布，静态解析另行处理。</summary>
    private (NodeRuntime Node, PortName Port)? OutputSource(PortName port) =>
        Container.OutputBindings is { } bindings
        && bindings.TryGetValue(port, out OutputBinding target)
        && context.Materialized(target.Source) is { } source
            ? (source, target.Port)
            : null;

    /// <summary>按输出绑定构造一次发布：触发位取来源端口的触发值，动态输出转发成员内容，出处改指容器端口。
    /// 来源未放行或未声明时触发位按触发处理。</summary>
    private Publication CreatePublication(long revision)
    {
        Dictionary<PortName, bool> triggers = [];
        Dictionary<PortName, IReadOnlyList<ContextValue>> content = [];
        foreach (Port port in Container.Outputs)
        {
            (NodeRuntime Node, PortName Port)? source = OutputSource(port.Name);
            if (port.Trigger)
            {
                bool released = source is { } found && found.Node.Released;
                bool fires = source is { } fire && fire.Node.Triggers(fire.Port);
                triggers[port.Name] = TriggerRules.Container(port, released, fires);
            }

            if (!port.IsConstant && source is { } actual && actual.Node.Released)
            {
                content[port.Name] = [.. actual.Node.OutputValues(actual.Port)
                    .Select(value => value with { Origin = new ContainerPortSource(Path, port.Name) })];
            }
        }

        return new Publication(revision, triggers, content);
    }

    /// <summary>容器在快照里的一刻状态：取消为取消，已发布且内容齐备为完成，其余为等待。</summary>
    public override ExecutableStateSnapshot Snapshot()
    {
        NodeState state;
        if (_canceled)
        {
            state = NodeState.Canceled;
        }
        else if (Progress.Published && ContentReady)
        {
            state = NodeState.Done;
        }
        else
        {
            state = NodeState.Pending;
        }

        return new ExecutableStateSnapshot(Path, state);
    }
}
