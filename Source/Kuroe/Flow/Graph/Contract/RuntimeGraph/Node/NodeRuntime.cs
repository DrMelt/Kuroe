using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.Flow.Graph.Contract.RuntimeGraph.Execution;
using Kuroe.Flow.Graph.Contract.RuntimeGraph.Readiness;
using Kuroe.Flow.Graph.Contract.StaticGraph;

using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Flow.Graph.Contract.RuntimeGraph.Node;

/// <summary>一个节点在任务内的运行期对象：节点定义与自身状态的合体。
/// 最近一次发布不可变，放行、版本、触发与端口取值都取自该发布。状态改动要求持有任务串行锁。</summary>
public abstract class NodeRuntime(GraphNode node, TimeProvider time) : ISourceState, IInputProgress
{
    /// <summary>提交时锁定的节点定义，不可变。</summary>
    public GraphNode Node { get; } = node;

    /// <summary>节点路径，在本任务内唯一标识节点。</summary>
    public NodePath Path => Node.Path;

    /// <summary>当前实例的进展与最近一次发布。</summary>
    public InputProgress Progress { get; private set; } = new(time);

    /// <summary>切换到指定实例的进展记录。旧记录由建立实例的容器保留。</summary>
    public virtual void SwitchProgress(InputProgress progress) => Progress = progress;

    /// <summary>产出已放行：有已发布产出且当前可消费。</summary>
    public bool Released => Progress.Published && Consumable;

    /// <summary>当前发布是否可消费，取消与节点自身的停驻状态在此表达。</summary>
    protected virtual bool Consumable => !Canceled;

    /// <summary>产出版本：发布时推进，作废后不回退。</summary>
    public long Revision => Progress.Revision;

    /// <summary>随任务取消。</summary>
    public abstract bool Canceled { get; }

    /// <summary>节点是否从输入端口取内容激活。</summary>
    public virtual bool NeedsInput => true;

    /// <summary>随任务进入取消态。</summary>
    public abstract void Cancel();

    /// <summary>节点被激活：派发型节点按就绪条件启动执行，其余类型消费本次激活的输入。</summary>
    public virtual void Activate(INodeContext context, INodeInputs inputs)
    {
    }

    /// <summary>取走本次激活产生的失败原因，取后不再返回同一原因。</summary>
    public virtual string? TakeFailure() => null;

    /// <summary>清除节点自身的失败，下一次激活重新尝试。</summary>
    public virtual void Retry()
    {
    }

    /// <summary>节点在快照里的一刻状态。</summary>
    public virtual ExecutableStateSnapshot Snapshot() => new(Path, NodeState.Pending);

    /// <summary>按输出端口取单段文本，端口没有已发布产出时为空。常量端口不进入发布，按静态解析读取。</summary>
    public string? PortText(PortName port) => Progress.Publication?.Text(port);

    /// <summary>按输出端口取已发布产出：每条给出出处与取值文本。没有已发布产出时为空。常量端口不进入发布，按静态解析读取。</summary>
    public IReadOnlyList<ContextValue> OutputValues(PortName port) =>
        Progress.Publication?.Output(port) ?? [];

    /// <summary>该输出端口在最近一次发布中是否触发下游。没有触发值的端口恒为 true。</summary>
    public bool Triggers(PortName port) => Progress.Publication?.Fires(port) ?? true;

    long IInputProgress.ConsumedRevision(ConsumptionKey key) => Progress.ConsumedRevision(key);

    void IInputProgress.Consume(InputGroup group, IReadinessSources sources) => Progress.Consume(group, sources);

    int IInputProgress.Executions => Progress.Executions;

    bool IInputProgress.Published => Progress.Published;

    bool IInputProgress.ResumePending => Progress.ResumePending;
}
