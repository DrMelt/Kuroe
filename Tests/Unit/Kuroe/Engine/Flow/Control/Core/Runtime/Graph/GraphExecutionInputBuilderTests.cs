using Kuroe.Flow.Graph.Contract.StaticGraph;
using Kuroe.Flow.Control.Runtime.Graph;
using Kuroe.Flow.Control.Runtime.Node;
using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.Flow.Graph.Contract.RuntimeGraph.Execution;
using Kuroe.Flow.Graph.Contract.RuntimeGraph.Node;
using Kuroe.Flow.Graph.Contract.RuntimeGraph.PortContract;

using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.FlowDescription.Definition.Contract.PortContract;
using Kuroe.Kernel.TaskModel.Contract;
using Xunit;

namespace Kuroe.Flow.Control.Tests.Runtime.Graph;

/// <summary>执行输入的端口文本与取值来自同一份完整取值，静态端口文本单独保留。</summary>
public sealed class GraphExecutionInputBuilderTests
{
    private static readonly PortName Content = new("正文");
    private static readonly PortName Fallback = new("默认");
    private static readonly PortName Static = TestExecutableNodeType.StaticPort;

    [Fact(DisplayName = "文本与完整输入一致")]
    public void TextsMatchTheFullInputs()
    {
        string longText = new('一', 2100);
        string longDefault = new('二', 2100);
        RuntimeExecutable node = Executable(longDefault);
        NodeGraph graph = new([], [node.Executable], []);
        NodeInputValues inputs = new(
            [new NodeInputValue(Content, PortTypes.Text, new ContextValue(new StartSource(Content), longText))],
            new HashSet<PortName> { Content },
            staticTexts: new PortTexts(new Dictionary<PortName, string> { [Static] = "静态值" }));

        GraphExecutionInput input = GraphExecutionInputBuilder.Build(new TaskId(1), node, inputs, null, graph);

        Assert.Equal(longText, input.Text(Content));
        Assert.Equal(longText, input.Inputs.Single(value => value.Port == Content).Text);

        Assert.Equal(longDefault, input.Text(Fallback));
        Assert.Equal(longDefault, input.Inputs.Single(value => value.Port == Fallback).Text);

        Assert.Equal("静态值", input.Text(Static));
        Assert.Contains(input.Inputs, value => value.Port == Static && value.Text == "静态值");
    }

    [Fact(DisplayName = "文本语义的自定义端口类型默认值进入输入")]
    public void CustomTextSemanticPortDefaultIsIncluded()
    {
        PortType audit = PortType.Create("Audit", PortSemantics.Text, PortMode.Plain, PortMode.Plain);
        RuntimeExecutable node = new(new ExecutableNode
        {
            Path = NodePath.Of("节点"),
            Type = TestNodeTypes.Executable,
            Spec = new ExecutableSpec(),
            Inputs = [new InputPort(Fallback, audit, defaultValue: "自定义默认")],
            Outputs = [],
            MaxExecutions = ExecutableSpec.DefaultMaxExecutions,
        }, TestTime.Clock());

        GraphExecutionInput input = GraphExecutionInputBuilder.Build(
            new TaskId(1),
            node,
            new NodeInputValues([], new HashSet<PortName>()),
            null,
            new NodeGraph([], [node.Executable], []));

        Assert.Equal("自定义默认", input.Text(Fallback));
    }

    [Fact(DisplayName = "执行输入携带节点声明的规则")]
    public void InputCarriesTheRulesDeclaredByTheNode()
    {
        PortName conclusion = new("结论");
        ExecutableNode executable = new()
        {
            Path = NodePath.Of("节点"),
            Type = TestNodeTypes.Executable,
            Spec = new ExecutableSpec
            {
                OutputValidation = new OutputValidation(
                    [new OutputRule("成稿", new OutputExpression.Port(conclusion), "必须交回结论")]),
            },
            Outputs = [new Port(conclusion, PortTypes.Text)],
            MaxExecutions = ExecutableSpec.DefaultMaxExecutions,
        };
        RuntimeExecutable node = new(executable, TestTime.Clock());
        NodeInputValues inputs = new([], new HashSet<PortName>());

        GraphExecutionInput input = GraphExecutionInputBuilder.Build(
            new TaskId(1),
            node,
            inputs,
            null,
            new NodeGraph([], [executable], []));

        Kernel.Execution.Contract.Rule.ExecutionRule rule =
            Assert.Single(input.Rules?.Rules ?? throw new InvalidOperationException("规则表不应为空。"));
        Assert.Equal("成稿", rule.Name.Value);
        Assert.Equal("必须交回结论", rule.Message);
        Assert.Equal(
            conclusion.Value,
            Assert.IsType<Kernel.Execution.Contract.Rule.ExecutionExpression.Port>(rule.Expression).Name.Value);
    }

    [Fact(DisplayName = "节点未声明规则时执行输入没有规则")]
    public void InputHasNoRulesWhenTheNodeDeclaresNone()
    {
        RuntimeExecutable node = Executable("兜底");
        NodeInputValues inputs = new([], new HashSet<PortName>());

        GraphExecutionInput input = GraphExecutionInputBuilder.Build(
            new TaskId(1),
            node,
            inputs,
            null,
            new NodeGraph([], [node.Executable], []));

        Assert.Null(input.Rules);
    }

    [Fact(DisplayName = "静态内容输入报告其开始端口")]
    public void StaticContentInputReportsItsStartPort()
    {
        PortName start = new("来源");
        PortName target = new("目标");
        ExecutableNode executable = StaticExecutable(
            new InputPort(target, PortTypes.Text),
            new InputBinding(NodePath.Of("节点"), BindingSource.ForStart(start), target, Role: BindingRole.Static));
        NodeGraph graph = new(
            [new Port(start, PortTypes.Text, mode: PortMode.Constant)],
            [executable],
            [],
            staticInputs: new Dictionary<NodePath, IReadOnlyDictionary<PortName, StaticResolution>>
            {
                [executable.Path] = new Dictionary<PortName, StaticResolution>
                {
                    [target] = StaticResolution.StartFixed(start, "来源值"),
                },
            });

        InputValue value = Build(executable, graph, target, "来源值");

        Assert.Equal(target, value.Port);
        Assert.Equal("来源值", value.Text);
        Assert.Equal(start, Assert.IsType<StartSource>(value.Origin).Port);
    }

    [Fact(DisplayName = "静态内容输入报告其常量来源")]
    public void StaticContentInputReportsItsConstantSource()
    {
        PortName output = new("要求");
        PortName target = new("目标");
        ExecutableNode upstream = new()
        {
            Path = NodePath.Of("上游"),
            Type = TestNodeTypes.Executable,
            Spec = new ExecutableSpec(),
            Outputs = [new Port(output, PortTypes.Text, mode: PortMode.Constant, value: "固定值")],
            MaxExecutions = ExecutableSpec.DefaultMaxExecutions,
        };
        ExecutableNode executable = StaticExecutable(
            new InputPort(target, PortTypes.Text),
            new InputBinding(NodePath.Of("节点"), BindingSource.ForNode(upstream.Path, output), target, Role: BindingRole.Static));
        NodeGraph graph = new(
            [],
            [upstream, executable],
            [],
            staticInputs: new Dictionary<NodePath, IReadOnlyDictionary<PortName, StaticResolution>>
            {
                [executable.Path] = new Dictionary<PortName, StaticResolution>
                {
                    [target] = StaticResolution.Literal(upstream.Path, output, "固定值"),
                },
            });

        InputValue value = Build(executable, graph, target, "固定值");

        ConstantSource source = Assert.IsType<ConstantSource>(value.Origin);
        Assert.Equal(upstream.Path, source.Node);
        Assert.Equal(output, source.Port);
    }

    [Fact(DisplayName = "静态内容输入报告其默认值")]
    public void StaticContentInputReportsItsDefault()
    {
        PortName target = new("目标");
        ExecutableNode executable = StaticExecutable(
            new InputPort(target, PortTypes.Text, defaultValue: "兜底"));
        NodeGraph graph = new(
            [],
            [executable],
            [],
            staticInputs: new Dictionary<NodePath, IReadOnlyDictionary<PortName, StaticResolution>>
            {
                [executable.Path] = new Dictionary<PortName, StaticResolution>
                {
                    [target] = StaticResolution.Default(executable.Path, target, "兜底"),
                },
            });

        InputValue value = Build(executable, graph, target, "兜底");

        DefaultSource source = Assert.IsType<DefaultSource>(value.Origin);
        Assert.Equal(executable.Path, source.Node);
        Assert.Equal(target, source.Port);
    }

    private static InputValue Build(ExecutableNode executable, NodeGraph graph, PortName port, string text)
    {
        RuntimeExecutable node = new(executable, TestTime.Clock());
        NodeInputValues inputs = new(
            [],
            new HashSet<PortName>(),
            staticTexts: new PortTexts(new Dictionary<PortName, string> { [port] = text }));

        GraphExecutionInput input = GraphExecutionInputBuilder.Build(new TaskId(1), node, inputs, null, graph);

        return Assert.Single(input.Inputs);
    }

    private static ExecutableNode StaticExecutable(InputPort input, InputBinding? binding = null) => new()
    {
        Path = NodePath.Of("节点"),
        Type = TestNodeTypes.Executable,
        Spec = new ExecutableSpec(),
        Inputs = [input],
        InputBindings = binding is { } value ? new Dictionary<PortName, InputBinding> { [input.Name] = value } : null,
        Outputs = [],
        MaxExecutions = ExecutableSpec.DefaultMaxExecutions,
    };

    private static RuntimeExecutable Executable(string fallback) => new(new ExecutableNode
    {
        Path = NodePath.Of("节点"),
        Type = TestNodeTypes.Executable,
        Spec = new ExecutableSpec(),
        Inputs =
        [
            new InputPort(Content),
            new InputPort(Fallback, PortTypes.Text, defaultValue: fallback),
            new InputPort(Static, PortTypes.Text),
        ],
        Outputs = [],
        MaxExecutions = ExecutableSpec.DefaultMaxExecutions,
    }, TestTime.Clock());
}
