using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.FlowDescription.Definition.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.TaskModel.Contract;
using Kuroe.Maf.Definition;
using Xunit;

namespace Kuroe.Maf.Compilation.Tests;

/// <summary>规则引用的端口必须落在执行输出端口集合内：定义层的可交回端口与 MAF 的执行端口口径一致。
/// 动态端口与运行期常量端口都由执行产出，装配期已定值的固定常量端口在两层都排除。</summary>
public sealed class MafExecutablePortAlignmentTests
{
    private static readonly PortName Text = new("正文");
    private static readonly PortName Signal = new("结论");
    private static readonly PortName Runtime = new("计划");
    private static readonly PortName Fixed = new("版本");

    [Fact(DisplayName = "逐次发布的节点两层给出一致的执行端口")]
    public void RepeatedNodesAgreeOnTheExecutablePorts()
    {
        IReadOnlyList<Port> outputs =
        [
            new Port(Text, PortTypes.Text),
            new Port(Signal, PortTypes.Signal, mode: PortMode.Trigger),
            new Port(Fixed, PortTypes.Text, value: "v1", mode: PortMode.Constant),
        ];

        Assert.Equal([Text, Signal], Submittable(outputs, NodeEmission.Repeated));
        Assert.Equal(Submittable(outputs, NodeEmission.Repeated), Executable(outputs));
    }

    [Fact(DisplayName = "单次发布节点的运行期常量端口两层都算执行端口")]
    public void OnceNodesAgreeOnTheRuntimeConstant()
    {
        IReadOnlyList<Port> outputs =
        [
            new Port(Runtime, PortTypes.Text, mode: PortMode.Constant),
            new Port(Fixed, PortTypes.Text, value: "v1", mode: PortMode.Constant),
        ];

        Assert.Equal([Runtime], Submittable(outputs, NodeEmission.Once));
        Assert.Equal(Submittable(outputs, NodeEmission.Once), Executable(outputs));
    }

    /// <summary>定义层的可交回端口名，按声明序。</summary>
    private static IReadOnlyList<PortName> Submittable(IReadOnlyList<Port> outputs, NodeEmission emission) =>
        [.. PortRules.SubmittablePorts(outputs, emission).Select(port => port.Name)];

    /// <summary>MAF 侧由执行产出的端口名，按端口计划顺序。</summary>
    private static IReadOnlyList<PortName> Executable(IReadOnlyList<Port> outputs) =>
        [.. Plan(outputs).ExecutablePorts().Select(port => port.Name)];

    /// <summary>把同一份输出声明投影成 MAF 输出端口计划。</summary>
    private static IReadOnlyList<MafOutputPort> Plan(IReadOnlyList<Port> outputs) =>
    [
        .. outputs.Select(port => new MafOutputPort(port.Name, Kind(port.Type), port.Trigger)
        {
            Constant = port.IsConstant,
            Value = port.Value,
        }),
    ];

    /// <summary>端口类型到执行端口种类的对应。</summary>
    private static ExecutionPortKind Kind(PortType type) =>
        type.Semantics switch
        {
            PortSemantics.Context => ExecutionPortKind.Context,
            PortSemantics.Signal => ExecutionPortKind.Signal,
            _ => ExecutionPortKind.Text,
        };
}