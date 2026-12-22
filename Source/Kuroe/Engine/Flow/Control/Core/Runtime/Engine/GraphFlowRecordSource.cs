using Kuroe.Flow.Control.Runtime.Graph;
using Kuroe.Kernel.Control.Contract;
using Kuroe.Flow.Record.Contract;
using Kuroe.Flow.Graph.Contract.Graph.Record;
using Kuroe.Kernel.TaskModel.Record.Contract;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Flow.Control.Runtime.Engine;

/// <summary>图流程的存档捕获：流程定义与节点、端口状态。</summary>
public sealed class GraphFlowRecordSource : IFlowRecordSource
{
    /// <inheritdoc/>
    public FlowRecord CaptureRecord(ITaskFlowContext task)
    {
        if (task.FlowState is not GraphFlowState state || state.Definition is not { } definition)
        {
            throw new InvalidOperationException("图流程任务没有流程快照，不能写存档。");
        }

        TaskRuntime runtime = state.Runtime;
        FlowSeed seed = task.Control?.CaptureSeed() ?? FlowSeed.Empty;

        return new FlowRecord(
            new FlowIdentity(definition.Name, GraphFlowKind.Value, GraphFlowIdentity.Implementation),
            definition,
            new GraphFlowStateRecord(
                new TaskStartSnapshot(state.Inputs, state.StartTexts.Texts),
                [.. runtime.Materializer.Materialized
                    .Select(node => ((INodeRecordSource)node).CaptureRecord())
                    .OfType<NodeRecord>()],
                [.. runtime.Materializer.Materialized
                    .SelectMany(node => ((IPortRecordSource)node).CapturePorts())],
                seed,
                [.. state.Executions.Select(execution => new GraphExecutionInstanceRecord(
                    execution.Id,
                    execution.Input.Instance))]));
    }
}