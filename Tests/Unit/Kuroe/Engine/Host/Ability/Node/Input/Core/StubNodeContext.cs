using Kuroe.Flow.Graph.Contract.StaticGraph;
using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.Flow.Graph.Contract.RuntimeGraph.Execution;
using Kuroe.Flow.Graph.Contract.RuntimeGraph.Node;
using Kuroe.Flow.Graph.Contract.RuntimeGraph.Readiness;

using Kuroe.FlowDescription.Definition.Contract.PortContract;
using Kuroe.Kernel.TaskModel.Contract;
using Kuroe.TestSupport;

namespace Kuroe.Host.Ability.Node.Input.Tests;

/// <summary>测试用的任务上下文：给出一个由已发布来源驱动的输入侧方案，其余成员不参与。</summary>
internal sealed class StubNodeContext : INodeContext
{
    private static readonly NodePath SourcePath = NodePath.Of("整体", "来源");

    public TaskId Id { get; } = new(1);

    public TimeProvider Time => TestTime.Clock();

    public NodeInputPlan? Plan(NodePath node) => new()
    {
        Groups =
        [
            new InputGroup(
            [
                new InputBinding(
                    NodePath.Of("整体", "输入"),
                    BindingSource.ForNode(SourcePath, new PortName("目标")),
                    new PortName("目标"),
                    PortTypes.Text),
            ]),
        ],
    };

    public NodeRuntime Runtime(NodePath node) => throw new NotSupportedException();

    public NodeRuntime? Materialized(NodePath node) => null;

    public IReadOnlyList<ContextValue> OutputValues(BindingSource source) => [];

    public ISourceState Source(BindingSource source) => new ReleasedSource();

    /// <summary>测试用的来源状态：已放行，版本固定为 1。</summary>
    private sealed class ReleasedSource : ISourceState
    {
        public bool Released => true;

        public long Revision => 1;
    }
}