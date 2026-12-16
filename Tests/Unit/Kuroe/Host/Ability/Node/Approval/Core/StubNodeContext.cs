using Kuroe.Flow.Graph.Contract.StaticGraph;
using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.Flow.Graph.Contract.RuntimeGraph.Execution;
using Kuroe.Flow.Graph.Contract.RuntimeGraph.Node;
using Kuroe.Flow.Graph.Contract.RuntimeGraph.Readiness;

using Kuroe.Kernel.TaskModel.Contract;
using Kuroe.TestSupport;

namespace Kuroe.Host.Ability.Node.Approval.Tests;

/// <summary>测试用的任务上下文：守位用例只把它当登记的分组键，其余成员不参与。</summary>
internal sealed class StubNodeContext : INodeContext
{
    public TaskId Id { get; } = new(1);

    public TimeProvider Time => TestTime.Clock();

    public NodeInputPlan? Plan(NodePath node) => throw new NotSupportedException();

    public NodeRuntime Runtime(NodePath node) => throw new NotSupportedException();

    public NodeRuntime? Materialized(NodePath node) => throw new NotSupportedException();

    public IReadOnlyList<ContextValue> OutputValues(BindingSource source) => throw new NotSupportedException();

    public ISourceState Source(BindingSource source) => throw new NotSupportedException();
}