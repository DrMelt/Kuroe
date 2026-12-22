using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.Flow.Graph.Contract.RuntimeGraph.Execution;
using Kuroe.Flow.Graph.Contract.RuntimeGraph.Readiness;
using Kuroe.Flow.Graph.Contract.StaticGraph;

using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Flow.Graph.Contract.RuntimeGraph.Node;

/// <summary>引擎给节点实现的机制入口：来源状态、来源内容、输入侧方案与运行期对象。读写要求持有任务串行锁。</summary>
public interface INodeContext : IReadinessSources
{
    /// <summary>所属任务的标识，节点用它登记外部输入。</summary>
    TaskId Id { get; }

    /// <summary>打时间戳用的时钟。</summary>
    TimeProvider Time { get; }

    /// <summary>某节点的输入侧方案，开始端口没有方案。</summary>
    NodeInputPlan? Plan(NodePath node);

    /// <summary>某节点的运行期节点，未实例化时按图定义建出，任务已取消时落在取消态。</summary>
    NodeRuntime Runtime(NodePath node);

    /// <summary>某节点已实例化的运行期节点，未实例化时为空。只读路径用它，不建实例。</summary>
    NodeRuntime? Materialized(NodePath node);

    /// <summary>来源端口的内容产出。开始来源读流程开始端口，节点来源读最近一次发布。</summary>
    IReadOnlyList<ContextValue> OutputValues(BindingSource source);

    /// <summary>静态读取的来源取值：开始常量端口读任务启动时的固定文本，其余与 <see cref="OutputValues"/> 相同。</summary>
    IReadOnlyList<ContextValue> StaticValues(BindingSource source) => OutputValues(source);
}
