using Kuroe.Flow.Graph.Contract.StaticGraph;
using Kuroe.Flow.Graph.Contract.Graph.Record;
using Kuroe.Flow.Graph.Contract.RuntimeGraph;
using Kuroe.Flow.Graph.Contract.RuntimeGraph.Execution;
using Kuroe.Flow.Record.Contract;
using Kuroe.Flow.Graph.Contract.RuntimeGraph.Node;
using Kuroe.Flow.Graph.Contract.RuntimeGraph.Readiness;

using ExecutableNode = Kuroe.Flow.Graph.Contract.StaticGraph.ExecutableNode;

using Kuroe.Flow.Graph.Contract.Runtime.Node;
using Kuroe.Kernel.Control.Contract;
using Kuroe.Kernel.TaskModel.Contract;
using Kuroe.Kernel.Execution.Contract.PortContract;
namespace Kuroe.Flow.Control.Runtime.Node;

/// <summary>一个执行节点在任务内的运行时对象：执行节点定义与节点自身状态的合体，交回与产出也记在它上面。
/// 待收口的交回按执行记，发布后只保留已发布那次，产出锚指向已发布的那次执行。
/// 节点状态只经推进方法改动，读写都要求持有 <see cref="ITaskFlowContext.Gate"/>。</summary>
internal sealed class RuntimeExecutable(
    ExecutableNode executable,
    TimeProvider time) : RuntimeNode(executable, time)
{
    /// <summary>提交时锁定的执行节点定义，不可变。</summary>
    public ExecutableNode Executable { get; } = executable;

    private bool _canceled;

    /// <summary>在跑的执行数。推进时经 <see cref="AddActive"/> 与 <see cref="ReleaseActive"/> 改动。</summary>
    public int Active { get; private set; }

    /// <summary>是否仍有在跑的执行。</summary>
    public bool HasActive => Active > 0;

    /// <summary>已启动的执行数。</summary>
    public int Executions => Progress.Executions;

    /// <summary>停在阻塞时的原因，未阻塞时为空。</summary>
    public NodeBlock? Block => Progress.Block;

    /// <summary>当前阻塞是否已有可派发的恢复计划。</summary>
    public bool HasRestorePlan { get; set; }

    /// <summary>是否等待恢复时重新派发一次。</summary>
    public bool ResumePending => Progress.ResumePending;

    /// <summary>随任务取消。</summary>
    public override bool Canceled => _canceled;

    /// <summary>产出可消费：不在阻塞与取消。</summary>
    protected override bool Consumable => Block is null && !Canceled;

    /// <summary>随任务进入取消态，解除当前阻塞。</summary>
    public override void Cancel()
    {
        _canceled = true;
        ClearBlock();
    }

    /// <summary>记下恢复重派请求，供恢复时越过就绪条件重新派发使用。</summary>
    public void RequestResume() => Progress.RequestResume();

    /// <summary>恢复重派请求已消耗。</summary>
    public void ClearResume() => Progress.ClearResume();

    /// <summary>置为阻塞。已取消的节点不接受阻塞。</summary>
    public void EnterBlocked(NodeBlock block)
    {
        if (_canceled)
        {
            return;
        }

        Progress.Block = block;
    }

    /// <summary>解除阻塞，恢复开始与任务取消时使用。</summary>
    public void ClearBlock() => Progress.Block = null;

    /// <summary>按执行结果发布。</summary>
    public void Publish(GraphExecution execution) =>
        Publish(execution, execution.Output
            ?? throw new InvalidOperationException($"节点 {Path} 的成功执行没有结果。"));

    /// <summary>产出发布：只映射执行结果中存在的端口，缺失端口不补值、不补触发。
    /// 触发位与内容只来自已产出端口。版本单调递增，下游据此重新评估。</summary>
    public void Publish(GraphExecution execution, ExecutionOutput output)
    {
        if (output.Kind != ExecutionOutputKind.Ports)
        {
            throw new InvalidOperationException($"节点 {Path} 收到未装配的执行产出。");
        }

        long revision = Progress.NextRevision();
        Dictionary<PortName, bool> triggers = [];
        Dictionary<PortName, IReadOnlyList<ContextValue>> content = [];
        foreach (ExecutionOutputValue value in output.Values)
        {
            PortName port = new(value.Port.Value);
            triggers[port] = value.Fires;
            if (value.Parts.Count > 0)
            {
                content[port] =
                [
                    .. value.Parts.Select(part => new ContextValue(
                        GraphRecordSources.Read(part.SourceKey ?? throw new InvalidOperationException(
                            $"节点 {Path} 的端口 {port} 内容段缺少来源标识。")),
                        part.Text)),
                ];
            }
            else if (value.Text is { Length: > 0 } text)
            {
                content[port] = [new ContextValue(new ExecutionSource(execution.Id, Path, port), text)];
            }
        }

        Progress.Publish(new Publication(revision, triggers, content));
    }

    /// <summary>记一轮派发。调用点唯一：任务登记执行时。</summary>
    public void RecordExecution() => Progress.Started();

    /// <summary>启动即登记方案内全部取值来源的当前版本，防止同版本重复触发。</summary>
    public void Consume(NodeInputPlan plan, IReadinessSources sources)
    {
        foreach (InputGroup group in plan.Groups)
        {
            Progress.Consume(group, sources);
        }
    }

    /// <summary>一个已启动的执行终结，在跑数减一。</summary>
    public void ReleaseActive()
    {
        if (Active > 0)
        {
            Active--;
        }
    }

    /// <summary>记下新启动的执行。</summary>
    public void AddActive() => Active++;



    /// <summary>捕获执行节点的进展、发布与阻塞状态。</summary>
    public override NodeRecord? CaptureRecord() =>
        new ExecutableNodeRecord(Path, CaptureProgress());

    /// <summary>从存档恢复执行节点的进展、发布与阻塞状态。</summary>
    public override void RestoreRecord(NodeRecord record, INodeRestoreContext context)
    {
        if (record is not ExecutableNodeRecord state)
        {
            throw new ArgumentException($"执行节点 {Path} 收到 {record.GetType().Name} 记录。", nameof(record));
        }

        RestoreProgress(state.Common);
        HasRestorePlan = false;
    }

    /// <summary>执行节点在快照里的一刻状态。</summary>
    public override ExecutableStateSnapshot Snapshot()
    {
        NodeState state;
        if (Canceled)
        {
            state = NodeState.Canceled;
        }
        else if (Block is not null)
        {
            state = NodeState.Blocked;
        }
        else if (Active > 0)
        {
            state = NodeState.Running;
        }
        else
        {
            state = Progress.Published ? NodeState.Done : NodeState.Pending;
        }

        return new ExecutableStateSnapshot(Path, state, Block, HasRestorePlan);
    }
}
