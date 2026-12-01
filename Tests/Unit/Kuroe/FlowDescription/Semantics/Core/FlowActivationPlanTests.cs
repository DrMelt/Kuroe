using Kuroe.FlowDescription.Definition.Shared.Flow;
using Kuroe.FlowDescription.Definition.Shared.Model;
using Kuroe.FlowDescription.Definition.Shared.Nodes;
using Kuroe.FlowDescription.Definition.Shared.Ports;
using Kuroe.FlowDescription.Semantics.Shared;
using Kuroe.Kernel.Tasks.Shared;
using Xunit;

namespace Kuroe.FlowDescription.Semantics.Tests;

/// <summary>启动计划：启动方式、输入顺序、启动组、静态门限与容器成员计划。</summary>
public sealed class FlowActivationPlanTests
{
    private static readonly INodeType ExecutableType = new TestType("Test", new NodeTypeShape
    {
        DispatchesExecutions = true,
    });

    private static readonly INodeType ExternalType = new TestType("External", new NodeTypeShape
    {
        DispatchesExecutions = true,
        StartsUnaided = true,
    });

    private static readonly INodeType ContainerType = new TestType("Container", new NodeTypeShape
    {
        Organizes = true,
    });

    [Fact(DisplayName = "静态输入就绪后执行一次")]
    public void Static_inputs_start_once()
    {
        NodeSpec node = Executable("成员", [StaticInput("输入")], []) with
        {
            Bindings = new Dictionary<PortName, PortRef>
            {
                [new PortName("输入")] = PortRef.Start(new PortName("目标")),
            },
        };
        FlowActivationPlan plan = Plan(
            Container(node),
            "成员",
            new Port(new PortName("目标"), PortTypes.Text, value: "固定值"));

        Assert.Equal(FlowStartMode.StaticOnly, plan.StartMode);
        Assert.True(plan.StartsOnStart);
        Assert.Empty(plan.Groups);
        Assert.Single(plan.StaticInputs);
        Assert.Equal(NodeEmission.Repeated, plan.Emission);
    }

    [Fact(DisplayName = "开始组在任务启动时评估")]
    public void Start_group_starts_on_start()
    {
        NodeSpec node = Executable(
            "成员",
            [DynamicInput("输入")],
            [],
            [From(PortRef.Start(new PortName("目标")), "输入")]);
        FlowActivationPlan plan = Plan(
            Container(node),
            "成员",
            new Port(new PortName("目标"), PortTypes.Text));

        Assert.Equal(FlowStartMode.Driven, plan.StartMode);
        Assert.True(plan.StartsOnStart);
        FlowInputGroup group = Assert.Single(plan.Groups);
        Assert.True(Assert.Single(group.Inputs).Binding?.IsStart);
    }

    [Fact(DisplayName = "上游组不在任务启动时评估")]
    public void Upstream_group_waits_for_a_publication()
    {
        NodeSpec source = Executable("来源", [], [DynamicOutput("结果")]);
        NodeSpec target = Executable(
            "下游",
            [DynamicInput("输入")],
            [],
            [From(PortRef.Named(new NodeLabel("来源"), new PortName("结果")), "输入")]);
        FlowActivationPlan plan = Plan(Container(source, target), "下游");

        Assert.Equal(FlowStartMode.Driven, plan.StartMode);
        Assert.False(plan.StartsOnStart);
        Assert.Single(plan.Groups);
    }

    [Fact(DisplayName = "信号输入保留信号语义")]
    public void Signal_input_keeps_signal_semantics()
    {
        NodeSpec source = Executable("来源", [], [DynamicOutput("结果")]);
        NodeSpec target = Executable(
            "下游",
            [new InputPort(new PortName("输入"), PortTypes.Signal)],
            [],
            [From(PortRef.Named(new NodeLabel("来源"), new PortName("结果")), "输入")]);
        FlowActivationPlan plan = Plan(Container(source, target), "下游");

        FlowSemanticInput input = Assert.Single(Assert.Single(plan.Groups).Inputs);
        Assert.Equal(PortSemantics.Signal, input.Port.Type.Semantics);
    }

    [Fact(DisplayName = "触发输入保留触发标记")]
    public void Trigger_input_keeps_trigger_flag()
    {
        NodeSpec source = Executable("来源", [], [DynamicOutput("结果")]);
        NodeSpec target = Executable(
            "下游",
            [new InputPort(new PortName("输入"), PortTypes.Text, role: InputRole.Control)],
            [],
            [From(PortRef.Named(new NodeLabel("来源"), new PortName("结果")), "输入")]);
        FlowActivationPlan plan = Plan(Container(source, target), "下游");

        FlowSemanticInput input = Assert.Single(Assert.Single(plan.Groups).Inputs);
        Assert.Equal(InputRole.Control, input.Port.Role);
    }

    [Fact(DisplayName = "Context 输入排在输入顺序最前")]
    public void Context_input_is_first()
    {
        NodeSpec node = Executable(
            "成员",
            [StaticInput("文本"), new InputPort(new PortName("上下文"), PortTypes.Context)],
            []);
        FlowActivationPlan plan = Plan(Container(node), "成员");

        Assert.Equal(["上下文", "文本"], plan.Inputs.Select(input => input.Port.Name.Value));
    }

    [Fact(DisplayName = "外部激活节点在任务启动时评估")]
    public void External_node_starts_on_start()
    {
        NodeSpec node = External("成员", []);
        FlowActivationPlan plan = Plan(Container(node), "成员");

        Assert.Equal(FlowStartMode.External, plan.StartMode);
        Assert.True(plan.StartsOnStart);
    }

    [Fact(DisplayName = "容器计划给出直接成员与触发门控")]
    public void Container_plan_lists_members_and_gates()
    {
        NodeSpec member = Executable("成员", [], [DynamicOutput("结果")]);
        NodeSpec container = new()
        {
            Label = new NodeLabel("箱"),
            Type = ContainerType,
            Inputs = [new InputPort(new PortName("把关"), PortTypes.Text, role: InputRole.Control)],
            Forwarding = new Dictionary<PortName, ForwardMode> { [new PortName("把关")] = ForwardMode.Signal },
            From = [From(PortRef.Start(new PortName("目标")), "把关")],
            Nodes = [member],
        };
        FlowSemantics semantics = Analyze(Container(container), new Port(new PortName("目标"), PortTypes.Text));
        FlowContainerPlan plan = Assert.IsType<FlowContainerPlan>(semantics.Container(NodePath.Of("整体", "箱")));

        Assert.Equal([NodePath.Of("整体", "箱", "成员")], plan.Members);
        Assert.Equal(InputRole.Control, Assert.Single(plan.Gates).Port.Role);
        Assert.Equal(int.MaxValue, plan.MaxExecutions);
    }

    private static FlowActivationPlan Plan(NodeSpec root, string node, params Port[] startPorts) =>
        Assert.IsType<FlowActivationPlan>(
            Analyze(root, startPorts).Activation(NodePath.Of("整体", node)));

    private static FlowSemantics Analyze(NodeSpec root, params Port[] startPorts) =>
        new FlowSemanticsAnalyzer().Analyze(
            new FlowDefinition(new FlowName("计划"), null, startPorts, root));

    private static NodeSpec Container(params NodeSpec[] children) => new()
    {
        Label = new NodeLabel("整体"),
        Type = ContainerType,
        Nodes = children,
    };

    private static NodeSpec Executable(
        string label,
        IReadOnlyList<InputPort> inputs,
        IReadOnlyList<Port> outputs,
        IReadOnlyList<FromGroup>? from = null) =>
        Node(label, ExecutableType, inputs, outputs, from ?? []);

    private static NodeSpec External(
        string label,
        IReadOnlyList<InputPort> inputs) =>
        Node(label, ExternalType, inputs, [], []);

    private static NodeSpec Node(
        string label,
        INodeType type,
        IReadOnlyList<InputPort> inputs,
        IReadOnlyList<Port> outputs,
        IReadOnlyList<FromGroup> from) => new()
        {
            Label = new NodeLabel(label),
            Type = type,
            Spec = new ExecutableSpec(),
            Inputs = inputs,
            From = from,
            Outputs = outputs,
        };

    private static InputPort StaticInput(string name) =>
        new(new PortName(name), PortTypes.Text);

    private static InputPort DynamicInput(string name) => new(new PortName(name));

    private static Port DynamicOutput(string name) => new(new PortName(name), PortTypes.Text);

    private static FromGroup From(PortRef reference, string input) =>
        new([new FromLink(new PortName(input), reference)]);

    private sealed class TestType(string kind, NodeTypeShape shape) : INodeType
    {
        public NodeKind Kind { get; } = new(kind);

        public NodeTypeShape Shape { get; } = shape;
    }
}
