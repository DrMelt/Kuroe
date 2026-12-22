using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.FlowDescription.Semantics.Contract;

/// <summary>一个节点的语义解析：节点路径、声明、全部输入来源与输出来源。</summary>
public sealed record FlowSemanticNode(
    NodePath Path,
    NodeSpec Spec,
    IReadOnlyList<FlowSemanticInput> Inputs,
    IReadOnlyDictionary<PortName, FlowSemanticOutput> Outputs)
{
    /// <summary>容器发布触发，未配置时为空。</summary>
    public FlowSemanticTrigger? PublishTrigger { get; init; }

    /// <summary>是否为执行节点。</summary>
    public bool IsExecutable => Spec.Spec is not null && !Spec.IsContainer;

    /// <summary>按端口名取全部来源记录，动态输入可能来自多个启动组。</summary>
    public IEnumerable<FlowSemanticInput> FindInputs(PortName port) =>
        Inputs.Where(input => input.Port.Name == port);

    /// <summary>按端口名取输出来源，未声明时为空。</summary>
    public FlowSemanticOutput? FindOutput(PortName port) =>
        Outputs.GetValueOrDefault(port);
}