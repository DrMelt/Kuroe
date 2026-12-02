using Kuroe.FlowDescription.Definition.Shared.Model;
using Kuroe.FlowDescription.Definition.Shared.Ports;
using Kuroe.Kernel.Tasks.Shared;

namespace Kuroe.FlowDescription.Definition.Shared.Nodes;

/// <summary>统一节点：定义、引用、执行节点、输入节点与容器都落在同一表示上。
/// 有 <see cref="Use"/> 是引用库定义，否则由 <see cref="Type"/> 决定类型；有 <see cref="Nodes"/> 是容器，有 <see cref="Spec"/> 是执行节点或输入节点。
/// 定义条目写节点名，标签取节点名文本；引用条目写标签，节点名留空。</summary>
public sealed record NodeSpec
{
    /// <summary>定义条目的构造：标签取节点名的文本，名字是定义在库里的名字，标签是它在图里的标识段。</summary>
    public static NodeSpec Define(NodeName name) => new()
    {
        Name = name,
        Label = new NodeLabel(name.Value),
    };

    /// <summary>引用条目的构造：标识是使用处写下的标签，定义身份由被引用的定义给出。</summary>
    public static NodeSpec Reference(NodeLabel label, NodeName use) => new()
    {
        Label = label,
        Use = use,
    };

    /// <summary>节点名：定义条目的名字，节点库的注册名，也是 Use 引用的名字。引用条目为空。</summary>
    public NodeName? Name { get; init; }

    /// <summary>节点标签：节点在图里的标识段，同一容器内唯一且恒非空。定义条目取节点名的文本，引用条目取使用处写下的标签。</summary>
    public required NodeLabel Label { get; init; }

    /// <summary>节点类型的描述实例，类型专属声明封在 <see cref="INodeType"/> 里面。引用节点自身不写类型，由被引用的库定义决定，此处为空。</summary>
    public INodeType? Type { get; init; }

    /// <summary>节点声明的类型名，引用节点为空。</summary>
    public NodeKind? Kind => Type?.Kind;

    /// <summary>生效的节点类型名：展开后由定义的类型填入，只有展开前的引用节点为空。</summary>
    public NodeKind EffectiveKind => Type?.Kind
        ?? throw new InvalidOperationException($"节点 {Label.Value} 没有类型名，只有展开后的节点树可取生效类型。");

    /// <summary>引用的节点库定义名，非空即引用形态。</summary>
    public NodeName? Use { get; init; }

    /// <summary>输入端口声明：执行节点与容器共用，动态输入由 <see cref="From"/> 连接，静态输入由 <see cref="Bindings"/> 绑定；
    /// 成员用 @端口 引用容器传入端口。派发执行节点的 <see cref="PortTypes.Text"/> 输入端口可声明默认值，
    /// 默认值在 <see cref="From"/> 组没有连接该端口时提供内容。</summary>
    public IReadOnlyList<InputPort> Inputs { get; init; } = [];

    /// <summary>输入绑定：输入端口到来源端口引用，来源识别与 <see cref="From"/> 使用同一套作用域规则。
    /// 绑定是常量读取，来源必须是常量来源或父容器的 Constant 转发输入；版本读取一律经 <see cref="From"/>。</summary>
    public IReadOnlyDictionary<PortName, PortRef>? Bindings { get; init; }

    /// <summary>容器传入端口对成员的转发方式：Constant 在实例建立时取定文本，Signal 保留版本与触发位。只用于容器。</summary>
    public IReadOnlyDictionary<PortName, ForwardMode>? Forwarding { get; init; }

    /// <summary>上游 <see cref="From"/> 组：执行节点的组内输入全部齐备该组才成立，组间任一组成即可启动。
    /// 容器只有一组，作为成员的传入端口接线。触发门控条件随连接给出。库执行定义不写接线，由引用处注入；
    /// 库容器成员与装配层节点自身声明。</summary>
    public IReadOnlyList<FromGroup> From { get; init; } = [];

    /// <summary>输出端口表：所有节点共用。类型在编译期落定产出形态与消费方式，引用处按名字消费。
    /// 执行节点逐次交回动态 <see cref="PortTypes.Text"/> 与 <see cref="PortTypes.Signal"/> 端口值，常量输出由 Value 或 <see cref="NodeEmission.Once"/> 节点唯一一次执行提供；容器输出由 <see cref="Publish"/> 给出。</summary>
    public IReadOnlyList<Port> Outputs { get; init; } = [];

    /// <summary>容器的发布配置：输出来源与可选发布触发。只用于容器。</summary>
    public NodePublish? Publish { get; init; }

    /// <summary>产出模式的覆盖声明：引用执行节点时可覆盖库定义的产出模式，展开后并入执行配置。容器不使用。</summary>
    public NodeEmission? Emission { get; init; }

    /// <summary>节点自身的执行或发布次数上限：执行节点为执行次数，容器为发布次数。未写时由展开解析。</summary>
    public int? MaxExecutions { get; init; }

    /// <summary>有序子节点，非空即容器。容器自身不执行，发布来源齐备时作汇合点。</summary>
    public IReadOnlyList<NodeSpec>? Nodes { get; init; }

    /// <summary>声明输入端口表：流程声明优先，节点执行契约补上未声明的端口。</summary>
    public IReadOnlyList<InputPort> DeclaredInputs =>
        Type?.Shape.ContractInputs is { Count: > 0 } contract
            ? [.. Inputs, .. contract.Where(port => Inputs.All(input => input.Name != port.Name))]
            : Inputs;

    /// <summary>生效输入端口表：声明输入加 <see cref="From"/> 目标引入的内容端口。<see cref="From"/> 目标只在类型允许推断时补成 <see cref="PortTypes.Text"/> 内容输入。</summary>
    public IReadOnlyList<InputPort> EffectiveInputs
    {
        get
        {
            IReadOnlyList<InputPort> declared = DeclaredInputs;
            if (Type?.Shape.AcceptsInferredInputs != true || From.Count == 0)
            {
                return declared;
            }

            HashSet<PortName> names = [.. declared.Select(port => port.Name)];
            List<InputPort> inferred = [];
            foreach (PortName name in From
                .SelectMany(group => group.Links)
                .Select(link => link.Input)
                .Where(name => names.Add(name)))
            {
                inferred.Add(new InputPort(name, PortTypes.Text));
            }

            return inferred.Count > 0 ? [.. declared, .. inferred] : declared;
        }
    }

    /// <summary>按名字取生效输入端口声明，未声明时为空。</summary>
    public InputPort? FindInput(PortName name) => EffectiveInputs.Find(name);

    /// <summary>执行配置，非空即执行节点或输入节点，只有派发执行的类型会用到其中的执行方式。</summary>
    public ExecutableSpec? Spec { get; init; }

    /// <summary>节点是否组织子节点。结构以子节点表为准，类型形状只作声明依据。</summary>
    public bool IsContainer => Nodes is { Count: > 0 };
}
