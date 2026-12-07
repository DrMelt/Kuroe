using Kuroe.FlowDescription.Definition.Shared.Validation;
using Kuroe.FlowDescription.Definition.Shared.Model;
using Kuroe.FlowDescription.Definition.Shared.Nodes;
using Kuroe.FlowDescription.Definition.Shared.Ports;
using Kuroe.FlowDescription.Definition.Shared.Tests.Support;
using Kuroe.Kernel.Tasks.Shared;
using Xunit;

namespace Kuroe.FlowDescription.Definition.Shared.Tests.Validation;

/// <summary>输出校验规则：规则只属于派发执行的节点，规则名与表达式形状受约束，
/// 端口引用必须落在可交回输出端口集合内，规则数量、表达式深度与单项子表达式数量都有上限。</summary>
public sealed class NodeSpecRulesOutputTests
{
    private static readonly PortName Text = new("正文");
    private static readonly PortName Signal = new("结论");
    private static readonly PortName Fixed = new("固定");
    private static readonly PortName Unknown = new("不存在");

    [Fact(DisplayName = "派发执行的节点按规则表通过")]
    public void Dispatching_node_with_rules_passes() =>
        Assert.Empty(Errors(Executable(new OutputValidation([Rule("成稿", Port(Text))]))));

    [Fact(DisplayName = "没有规则表时不判定")]
    public void Node_without_rules_is_skipped() =>
        Assert.Empty(Errors(Executable(validation: null)));

    [Fact(DisplayName = "引用节点不能携带规则")]
    public void Reference_node_cannot_carry_rules()
    {
        NodeSpec node = NodeSpec.Reference(new NodeLabel("副本"), new NodeName("写作")) with
        {
            Type = ExecutableType(),
            Spec = new ExecutableSpec { OutputValidation = new OutputValidation([Rule("成稿", Port(Text))]) },
            Outputs = Outputs("固定值"),
        };

        Assert.Equal(
            ["引用节点不能声明输出校验规则，规则属于被引用的定义。"],
            Errors(node));
    }

    [Fact(DisplayName = "容器不能携带规则")]
    public void Container_cannot_carry_rules()
    {
        NodeSpec node = NodeSpec.Define(new NodeName("组")) with
        {
            Type = new TestNodeType(new NodeKind("Container"), new NodeTypeShape { Organizes = true }),
            Spec = new ExecutableSpec { OutputValidation = new OutputValidation([Rule("成稿", Port(Text))]) },
            Nodes = [Executable(validation: null)],
            Outputs = Outputs("固定值"),
        };

        Assert.Equal(["容器不是执行节点，不能声明输出校验规则。"], Errors(node));
    }

    [Fact(DisplayName = "不派发执行的节点不能携带规则")]
    public void Non_dispatching_node_cannot_carry_rules()
    {
        NodeSpec node = NodeSpec.Define(new NodeName("承接")) with
        {
            Type = new TestNodeType(new NodeKind("Passive"), new NodeTypeShape
            {
                InputTypes = [PortTypes.Text],
                OutputTypes = [PortTypes.Text],
            }),
            Spec = new ExecutableSpec { OutputValidation = new OutputValidation([Rule("成稿", Port(Text))]) },
            Outputs = Outputs("固定值"),
        };

        Assert.Equal(["Passive 节点不派发执行，不能声明输出校验规则。"], Errors(node));
    }

    [Fact(DisplayName = "规则名不能是空白")]
    public void Rule_name_cannot_be_blank() =>
        Assert.Equal(
            ["输出校验规则名不能为空。"],
            Errors(Executable(new OutputValidation([Rule("  ", Port(Text))]))));

    [Fact(DisplayName = "规则名在表内唯一")]
    public void Rule_names_are_unique_in_a_table() =>
        Assert.Equal(
            ["输出校验规则名 成稿 重复。"],
            Errors(Executable(new OutputValidation([Rule("成稿", Port(Text)), Rule("成稿", Port(Signal))]))));

    [Fact(DisplayName = "空 All 被拒绝")]
    public void Empty_all_is_rejected() =>
        Assert.Equal(
            ["输出校验规则 成稿 的 All 至少要写一个表达式。"],
            Errors(Executable(new OutputValidation([Rule("成稿", new OutputExpression.All([]))]))));

    [Fact(DisplayName = "空 Any 被拒绝")]
    public void Empty_any_is_rejected() =>
        Assert.Equal(
            ["输出校验规则 成稿 的 Any 至少要写一个表达式。"],
            Errors(Executable(new OutputValidation([Rule("成稿", new OutputExpression.Any([]))]))));

    [Fact(DisplayName = "空 Count 子项被拒绝")]
    public void Empty_count_operands_are_rejected() =>
        Assert.Equal(
            ["输出校验规则 成稿 的 Count 至少要写一个表达式。"],
            Errors(Executable(new OutputValidation(
                [Rule("成稿", new OutputExpression.Count([], OutputComparison.AtLeast, 0))]))));

    [Fact(DisplayName = "Count 给定值超出子项数被拒绝")]
    public void Count_value_above_operand_count_is_rejected() =>
        Assert.Equal(
            ["输出校验规则 成稿 的 Count 给定值必须在 0 到 2 之间。"],
            Errors(Executable(new OutputValidation([Rule("成稿", Count(3))]))));

    [Fact(DisplayName = "Count 给定值为负被拒绝")]
    public void Count_value_below_zero_is_rejected() =>
        Assert.Equal(
            ["输出校验规则 成稿 的 Count 给定值必须在 0 到 2 之间。"],
            Errors(Executable(new OutputValidation([Rule("成稿", Count(-1))]))));

    [Fact(DisplayName = "Count 给定值落在子项数之内被接受")]
    public void Count_value_within_operand_count_passes() =>
        Assert.Empty(Errors(Executable(new OutputValidation([Rule("成稿", Count(2))]))));

    [Fact(DisplayName = "端口不在可交回输出端口集合内被拒绝")]
    public void Port_outside_the_submittable_set_is_rejected() =>
        Assert.Equal(
            [$"输出校验规则 成稿 的端口 {Unknown.Value} 不是可交回的输出端口。"],
            Errors(Executable(new OutputValidation([Rule("成稿", Port(Unknown))]))));

    [Fact(DisplayName = "固定常量端口不可交回，被拒")]
    public void Fixed_constant_port_is_not_submittable() =>
        Assert.Equal(
            [$"输出校验规则 成稿 的端口 {Fixed.Value} 不是可交回的输出端口。"],
            Errors(Executable(new OutputValidation([Rule("成稿", Port(Fixed))]))));

    [Fact(DisplayName = "运行期常量端口可交回")]
    public void Runtime_constant_port_is_submittable() =>
        Assert.Empty(Errors(Executable(
            new OutputValidation([Rule("成稿", Port(Fixed))]),
            emission: NodeEmission.Once,
            constantValue: null)));

    [Fact(DisplayName = "规则数量超过上限被拒绝")]
    public void Rules_above_the_limit_are_rejected()
    {
        OutputRule[] rules =
        [
            .. Enumerable.Range(0, OutputValidation.MaxRules + 1)
                .Select(index => Rule($"规则{index}", Port(Text))),
        ];

        Assert.Equal(
            [$"输出校验规则最多声明 {OutputValidation.MaxRules} 条。"],
            Errors(Executable(new OutputValidation(rules))));
    }

    [Fact(DisplayName = "表达式深度超过上限被拒绝")]
    public void Expression_deeper_than_the_limit_is_rejected()
    {
        OutputExpression expression = Port(Text);
        for (int index = 0; index < OutputValidation.MaxExpressionDepth; index++)
        {
            expression = new OutputExpression.Not(expression);
        }

        Assert.Equal(
            [$"输出校验规则 成稿 的表达式嵌套超过 {OutputValidation.MaxExpressionDepth} 层。"],
            Errors(Executable(new OutputValidation([Rule("成稿", expression)]))));
    }

    [Fact(DisplayName = "深度在上限之内的表达式被接受")]
    public void Expression_at_the_limit_is_accepted()
    {
        OutputExpression expression = Port(Text);
        for (int index = 0; index < OutputValidation.MaxExpressionDepth - 1; index++)
        {
            expression = new OutputExpression.Not(expression);
        }

        Assert.Empty(Errors(Executable(new OutputValidation([Rule("成稿", expression)]))));
    }

    [Fact(DisplayName = "单项子表达式数量超过上限被拒绝")]
    public void Operands_above_the_limit_are_rejected()
    {
        OutputExpression[] operands =
        [
            .. Enumerable.Range(0, OutputValidation.MaxOperands + 1).Select(_ => Port(Text)),
        ];

        Assert.Equal(
            [$"输出校验规则 成稿 的 All 子表达式最多 {OutputValidation.MaxOperands} 个。"],
            Errors(Executable(new OutputValidation([Rule("成稿", new OutputExpression.All(operands))]))));
    }

    [Fact(DisplayName = "子表达式数量在上限之内被接受")]
    public void Operands_at_the_limit_are_accepted()
    {
        OutputExpression[] operands =
        [
            .. Enumerable.Range(0, OutputValidation.MaxOperands).Select(_ => Port(Text)),
        ];

        Assert.Empty(Errors(Executable(new OutputValidation([Rule("成稿", new OutputExpression.All(operands))]))));
    }

    /// <summary>派发执行的节点：正文与结论两个动态输出，外加一个固定常量输出，固定值输出不能交回。</summary>
    private static NodeSpec Executable(
        OutputValidation? validation,
        NodeEmission emission = NodeEmission.Repeated,
        string? constantValue = "固定值") =>
        NodeSpec.Define(new NodeName("写作")) with
        {
            Type = ExecutableType(),
            Spec = new ExecutableSpec
            {
                Emission = emission,
                OutputValidation = validation,
            },
            Outputs = Outputs(constantValue),
        };

    private static TestNodeType ExecutableType() => new(new NodeKind("Executable"), new NodeTypeShape
    {
        DispatchesExecutions = true,
        InputTypes = [PortTypes.Text, PortTypes.Context, PortTypes.Signal],
        OutputTypes = [PortTypes.Text, PortTypes.Context, PortTypes.Signal],
    });

    /// <summary>输出端口表：正文与结论是动态端口，固定是常量端口，固定值给出时是固定常量端口，未给出时由执行产出。</summary>
    private static IReadOnlyList<Port> Outputs(string? constantValue) =>
    [
        new Port(Text, PortTypes.Text),
        new Port(Signal, PortTypes.Signal),
        new Port(Fixed, PortTypes.Text, value: constantValue, mode: PortMode.Constant),
    ];

    private static OutputRule Rule(string name, OutputExpression expression) => new(name, expression);

    private static OutputExpression.Port Port(PortName name) => new(name);

    /// <summary>对正文与结论统计成立个数的表达式。</summary>
    private static OutputExpression.Count Count(int value) =>
        new([Port(Text), Port(Signal)], OutputComparison.AtLeast, value);

    private static List<string> Errors(NodeSpec node)
    {
        List<string> errors = [];
        node.CheckOutputValidation(errors.Add);

        return errors;
    }
}