using Kuroe.Flow.Graph.Shared.StaticGraph;
using Kuroe.FlowDescription.Definition.Shared.Model;

using Kuroe.FlowDescription.Definition.Shared.Nodes;
using Kuroe.FlowDescription.Definition.Shared.Ports;
using Kuroe.Kernel.Tasks.Shared;
using Xunit;

namespace Kuroe.Flow.Graph.Shared.Tests.StaticGraph;

/// <summary>输入侧方案与端口绑定：启动组、执行上限与绑定的形状。</summary>
public sealed class NodeInputPlanTests
{
    [Fact(DisplayName = "方案默认使用共享执行上限")]
    public void Plan_defaults_to_the_shared_execution_limit()
    {
        NodeInputPlan plan = new();

        Assert.Equal(ExecutableSpec.DefaultMaxExecutions, plan.MaxExecutions);
        Assert.Empty(plan.Groups);
    }

    [Fact(DisplayName = "组只在绑定声明信号时由信号驱动")]
    public void Group_is_driven_by_signals_only_when_a_binding_signals()
    {
        InputBinding value = new(NodePath.Of("目标"), BindingSource.ForNode(NodePath.Of("成员"), new PortName("结论")), new PortName("目标"), PortTypes.Text);
        InputBinding signal = new(NodePath.Of("目标"), BindingSource.ForNode(NodePath.Of("成员"), new PortName("信号")), new PortName("目标"), PortTypes.Signal);

        InputGroup plain = new([value]);
        InputGroup driven = new([value, signal]);

        Assert.False(plain.DrivenBySignals);
        Assert.Empty(plain.Signals);
        Assert.True(driven.DrivenBySignals);
        Assert.Equal([signal], driven.Signals);
    }

    [Fact(DisplayName = "绑定携带来源端口目标输入与组")]
    public void Binding_carries_source_port_target_input_and_group()
    {
        InputBinding binding = new(
            NodePath.Of("目标"),
            BindingSource.ForNode(NodePath.Of("成员"), new PortName("任务")),
            new PortName("目标"),
            PortTypes.Text,
            Group: 3);

        Assert.Equal(NodePath.Of("成员"), binding.Source.Node);
        Assert.Equal(NodePath.Of("目标"), binding.Target);
        Assert.Equal(new PortName("任务"), binding.SourcePort);
        Assert.Equal(new PortName("目标"), binding.TargetInput);
        Assert.Equal(PortTypes.Text, binding.Type);
        Assert.Equal(3, binding.Group);
    }

    [Fact(DisplayName = "方案绑定携带目标输入")]
    public void Plan_binding_carries_the_target_input()
    {
        InputBinding binding = new(
            NodePath.Of("目标"),
            BindingSource.ForNode(NodePath.Of("成员"), new PortName("结果")),
            new PortName("目标"),
            PortTypes.Text);
        NodeInputPlan plan = NodeInputPlan.Of(new ExecutableSpec(), [binding], [], [], []);

        InputBinding planned = Assert.Single(Assert.Single(plan.Groups).Bindings);
        Assert.Equal(new PortName("目标"), planned.TargetInput);
    }

    [Fact(DisplayName = "只有静态输入时无需动态来源即可开始")]
    public void Only_static_inputs_make_a_plan_start_without_dynamic_source()
    {
        NodeInputPlan plan = NodeInputPlan.Of(
            new ExecutableSpec(),
            [],
            [new InputPort(new PortName("配置"), PortTypes.Text, defaultValue: "固定")],
            [],
            []);

        Assert.True(plan.StaticOnly);
        Assert.Empty(plan.Groups);
    }

    [Fact(DisplayName = "没有输入时静态就绪")]
    public void No_inputs_are_static_ready()
    {
        NodeInputPlan plan = NodeInputPlan.Of(new ExecutableSpec(), [], [], [], []);

        Assert.True(plan.StaticOnly);
        Assert.Empty(plan.Groups);
    }

    [Fact(DisplayName = "动态输入缺少来源时不开始")]
    public void Dynamic_inputs_do_not_start_without_a_source()
    {
        NodeInputPlan plan = NodeInputPlan.Of(
            new ExecutableSpec(),
            [],
            [new InputPort(new PortName("目标"), PortTypes.Text)],
            [],
            []);

        Assert.False(plan.StaticOnly);
    }

    [Fact(DisplayName = "容器方案把内容来源与门控分开")]
    public void Container_plan_separates_content_sources_from_gates()
    {
        NodePath containerPath = NodePath.Of("整体");
        NodePath first = NodePath.Of("整体", "成员");
        NodePath second = NodePath.Of("整体", "目标");
        PortName gate = new("把关");
        ContainerNode container = new()
        {
            Path = containerPath,
            Type = new TestNodeType(),
            Children =
            [
                new ExecutableNode { Path = first, Type = new TestNodeType(), Spec = new ExecutableSpec() },
                new ExecutableNode { Path = second, Type = new TestNodeType(), Spec = new ExecutableSpec() },
            ],
            InputBindings = new Dictionary<PortName, InputBinding>
            {
                [gate] = new(containerPath, BindingSource.ForNode(NodePath.Of("来源"), new PortName("信号")), gate, PortTypes.Signal, Role: BindingRole.Gate),
            },
        };

        NodeInputPlan plan = NodeInputPlan.Of(container);

        Assert.Equal([first, second], plan.ContentBindings.Select(binding => binding.Source.Node));
        Assert.Equal(
            [BindingRole.Dynamic, BindingRole.Dynamic, BindingRole.Gate],
            Assert.Single(plan.Groups).Bindings.Select(binding => binding.Role));
    }

    [Fact(DisplayName = "容器方案只把发布来源与发布触发放进启动组")]
    public void Container_plan_uses_publish_sources_and_trigger()
    {
        NodePath containerPath = NodePath.Of("整体");
        NodePath source = NodePath.Of("整体", "实施");
        NodePath trigger = NodePath.Of("整体", "检查");
        PortName output = new("结论");
        PortName content = new("结果");
        PortName signal = new("完成");
        ContainerNode container = new()
        {
            Path = containerPath,
            Type = new TestNodeType(),
            Children =
            [
                new ExecutableNode { Path = source, Type = new TestNodeType(), Spec = new ExecutableSpec() },
                new ExecutableNode { Path = trigger, Type = new TestNodeType(), Spec = new ExecutableSpec() },
            ],
            OutputBindings = new Dictionary<PortName, OutputBinding>
            {
                [output] = new OutputBinding(source, content),
            },
            PublishTrigger = new InputBinding(
                containerPath,
                BindingSource.ForNode(trigger, signal),
                Type: PortTypes.Signal,
                Trigger: true,
                Role: BindingRole.Dynamic,
                Group: 0),
        };

        NodeInputPlan plan = NodeInputPlan.Of(container);

        Assert.Equal([source], plan.ContentBindings.Select(binding => binding.Source.Node));
        Assert.Equal(
            [BindingRole.Gate, BindingRole.Dynamic],
            Assert.Single(plan.Groups).Bindings.Select(binding => binding.Role));
    }

    [Fact(DisplayName = "外部方案没有驱动组")]
    public void External_plan_has_no_driving_groups()
    {
        NodeInputPlan plan = NodeInputPlan.External();

        Assert.Equal(NodeStartMode.External, plan.StartMode);
        Assert.Empty(plan.Groups);
        Assert.Empty(plan.StaticBindings);
        Assert.Equal(int.MaxValue, plan.MaxExecutions);
    }

    private sealed class TestNodeType : INodeType
    {
        public NodeKind Kind => new("Container");

        public NodeTypeShape Shape => new() { Organizes = true };
    }
}
