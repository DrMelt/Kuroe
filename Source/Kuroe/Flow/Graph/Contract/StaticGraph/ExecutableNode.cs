using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.Flow.Graph.Contract.RuntimeGraph.Execution;
using Kuroe.Kernel.Execution.Contract.Identity;

using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.FlowDescription.Definition.Contract.PortContract;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Flow.Graph.Contract.StaticGraph;

/// <summary>一棵流程树展平后的一个执行节点及其解析结果。类型给出执行方式，只有形状声明派发执行的类型才真正启动执行。</summary>
public sealed record ExecutableNode : GraphNode
{
    /// <summary>节点类型的描述实例，类型专属声明封在它里面。</summary>
    public required INodeType Type { get; init; }

    /// <summary>节点类型名。</summary>
    public NodeKind Kind => Type.Kind;

    /// <summary>本节点执行的执行器身份，由节点类型声明，执行器绑定使用同一身份。</summary>
    public ExecutorIdentity Executor => NodeExecutors.Declared(Type);

    /// <summary>执行配置：输出校验与执行上限，编译期只把执行上限落定为生效值。</summary>
    public required ExecutableSpec Spec { get; init; }

    /// <summary>执行节点的输入端口表：名字、类型、默认值与静态标记，类型决定来源产出如何进入本节点。</summary>
    public override IReadOnlyList<InputPort> Inputs { get; init; } = [];

    /// <summary>执行节点的输出端口表：名字、类型与来源。常量输出由固定值或 <see cref="NodeEmission.Once"/> 节点唯一一次执行提供。</summary>
    public override IReadOnlyList<Port> Outputs { get; init; } = [];

    /// <summary>输出端口到内部来源端口的绑定：常量输出来源是本节点的静态输入。未声明来源时为空。</summary>
    public override IReadOnlyDictionary<PortName, OutputBinding>? OutputBindings { get; init; }

    /// <summary>执行次数的生效上限，配置链未声明时由编译落定为默认值。</summary>
    public override int MaxExecutions { get; init; } = ExecutableSpec.DefaultMaxExecutions;

    /// <summary>汇入本节点的驱动绑定，编译期落定，按编译顺序。输入侧方案与启动判定按它读数。</summary>
    public IReadOnlyList<InputBinding> Incoming { get; init; } = [];



    /// <summary>需经契约工具交回的输出端口：动态 <see cref="PortTypes.Text"/> 与 <see cref="PortTypes.Signal"/> 端口，以及由执行产出的常量端口。</summary>
    public IReadOnlyList<Port> RequiredPorts => PortRules.RequiringSubmission(Outputs, Spec.Emission);

    /// <summary>执行可交回的输出端口：全部动态端口与由执行产出的常量端口。</summary>
    public IReadOnlyList<Port> SubmittablePorts => PortRules.SubmittablePorts(Outputs, Spec.Emission);
}
