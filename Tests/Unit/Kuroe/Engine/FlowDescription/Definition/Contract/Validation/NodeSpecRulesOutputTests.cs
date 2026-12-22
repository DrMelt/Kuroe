using ErrorOr;
using Kuroe.FlowDescription.Definition.Contract.Validation;
using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.FlowDescription.Definition.Contract.PortContract;
using Kuroe.FlowDescription.Definition.Contract.Tests.Support;
using Kuroe.Kernel.TaskModel.Contract;
using Kuroe.TestSupport;
using Xunit;
using static Kuroe.TestSupport.ErrorAssertions;

namespace Kuroe.FlowDescription.Definition.Contract.Tests.Validation;

/// <summary>输出校验规则：规则只属于派发执行的节点，规则名与表达式形状受约束，
/// 端口引用必须落在可交回输出端口集合内，规则数量、表达式深度与单项子表达式数量都有上限。</summary>
public sealed class NodeSpecRulesOutputTests
{
    private const string FlowName = "测试";
    private const string ExecutableLabel = "写作";

    private static readonly PortName Text = new("正文");
    private static readonly PortName Signal = new("结论");
    private static readonly PortName Fixed = new("固定");
    private static readonly PortName Unknown = new("不存在");

    [Fact(DisplayName = "派发执行的节点按规则表通过")]
    public void DispatchingNodeWithRulesPasses() =>
        Assert.Empty(Errors(Executable(new OutputValidation([Rule("成稿", Port(Text))]))));

    [Fact(DisplayName = "没有规则表时不判定")]
    public void NodeWithoutRulesIsSkipped() =>
        Assert.Empty(Errors(Executable(validation: null)));

    [Fact(DisplayName = "引用节点不能携带规则")]
    public void ReferenceNodeCannotCarryRules()
    {
        NodeSpec node = NodeSpec.Reference(new NodeLabel("副本"), new NodeName("写作")) with
        {
            Type = ExecutableType(),
            Spec = new ExecutableSpec { OutputValidation = new OutputValidation([Rule("成稿", Port(Text))]) },
            Outputs = Outputs("固定值"),
        };

        AssertErrors(
            Errors(node),
            ExpectedError.Node(FlowName, node.Label.Value, "引用节点不能声明输出校验规则，规则属于被引用的定义。"));
    }

    [Fact(DisplayName = "容器不能携带规则")]
    public void ContainerCannotCarryRules()
    {
        NodeSpec node = NodeSpec.Define(new NodeName("组")) with
        {
            Type = new TestNodeType(new NodeKind("Container"), new NodeTypeShape { Organizes = true }),
            Spec = new ExecutableSpec { OutputValidation = new OutputValidation([Rule("成稿", Port(Text))]) },
            Nodes = [Executable(validation: null)],
            Outputs = Outputs("固定值"),
        };

        AssertErrors(
            Errors(node),
            ExpectedError.Node(FlowName, node.Label.Value, "容器不是执行节点，不能声明输出校验规则。"));
    }

    [Fact(DisplayName = "不派发执行的节点不能携带规则")]
    public void NonDispatchingNodeCannotCarryRules()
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

        AssertErrors(
            Errors(node),
            ExpectedError.Node(FlowName, node.Label.Value, "Passive 节点不派发执行，不能声明输出校验规则。"));
    }

    [Fact(DisplayName = "规则名不能是空白")]
    public void RuleNameCannotBeBlank() =>
        AssertErrors(
            Errors(Executable(new OutputValidation([Rule("  ", Port(Text))]))),
            ExpectedError.Node(FlowName, ExecutableLabel, "输出校验规则名不能为空。"));

    [Fact(DisplayName = "规则名在表内唯一")]
    public void RuleNamesAreUniqueInATable() =>
        AssertErrors(
            Errors(Executable(new OutputValidation([Rule("成稿", Port(Text)), Rule("成稿", Port(Signal))]))),
            ExpectedError.Node(FlowName, ExecutableLabel, "输出校验规则名 成稿 重复。"));

    [Fact(DisplayName = "空 All 被拒绝")]
    public void EmptyAllIsRejected() =>
        AssertErrors(
            Errors(Executable(new OutputValidation([Rule("成稿", new OutputExpression.All([]))]))),
            ExpectedError.Node(FlowName, ExecutableLabel, "输出校验规则 成稿 的 All 至少要写一个表达式。"));

    [Fact(DisplayName = "空 Any 被拒绝")]
    public void EmptyAnyIsRejected() =>
        AssertErrors(
            Errors(Executable(new OutputValidation([Rule("成稿", new OutputExpression.Any([]))]))),
            ExpectedError.Node(FlowName, ExecutableLabel, "输出校验规则 成稿 的 Any 至少要写一个表达式。"));

    [Fact(DisplayName = "空 Count 子项被拒绝")]
    public void EmptyCountOperandsAreRejected() =>
        AssertErrors(
            Errors(Executable(new OutputValidation(
                [Rule("成稿", new OutputExpression.Count([], OutputComparison.AtLeast, 0))]))),
            ExpectedError.Node(FlowName, ExecutableLabel, "输出校验规则 成稿 的 Count 至少要写一个表达式。"));

    [Fact(DisplayName = "Count 给定值超出子项数被拒绝")]
    public void CountValueAboveOperandCountIsRejected() =>
        AssertErrors(
            Errors(Executable(new OutputValidation([Rule("成稿", Count(3))]))),
            ExpectedError.Node(FlowName, ExecutableLabel, "输出校验规则 成稿 的 Count 给定值必须在 0 到 2 之间。"));

    [Fact(DisplayName = "Count 给定值为负被拒绝")]
    public void CountValueBelowZeroIsRejected() =>
        AssertErrors(
            Errors(Executable(new OutputValidation([Rule("成稿", Count(-1))]))),
            ExpectedError.Node(FlowName, ExecutableLabel, "输出校验规则 成稿 的 Count 给定值必须在 0 到 2 之间。"));

    [Fact(DisplayName = "Count 给定值落在子项数之内被接受")]
    public void CountValueWithinOperandCountPasses() =>
        Assert.Empty(Errors(Executable(new OutputValidation([Rule("成稿", Count(2))]))));

    [Fact(DisplayName = "端口不在可交回输出端口集合内被拒绝")]
    public void PortOutsideTheSubmittableSetIsRejected() =>
        AssertErrors(
            Errors(Executable(new OutputValidation([Rule("成稿", Port(Unknown))]))),
            ExpectedError.Node(FlowName, ExecutableLabel, $"输出校验规则 成稿 的端口 {Unknown.Value} 不是可交回的输出端口。"));

    [Fact(DisplayName = "固定常量端口不可交回，被拒")]
    public void FixedConstantPortIsNotSubmittable() =>
        AssertErrors(
            Errors(Executable(new OutputValidation([Rule("成稿", Port(Fixed))]))),
            ExpectedError.Node(FlowName, ExecutableLabel, $"输出校验规则 成稿 的端口 {Fixed.Value} 不是可交回的输出端口。"));

    [Fact(DisplayName = "运行期常量端口可交回")]
    public void RuntimeConstantPortIsSubmittable() =>
        Assert.Empty(Errors(Executable(
            new OutputValidation([Rule("成稿", Port(Fixed))]),
            emission: NodeEmission.Once,
            constantValue: null)));

    [Fact(DisplayName = "规则数量超过上限被拒绝")]
    public void RulesAboveTheLimitAreRejected()
    {
        OutputRule[] rules =
        [
            .. Enumerable.Range(0, OutputValidation.MaxRules + 1)
                .Select(index => Rule($"规则{index}", Port(Text))),
        ];

        AssertErrors(
            Errors(Executable(new OutputValidation(rules))),
            ExpectedError.Node(FlowName, ExecutableLabel, $"输出校验规则最多声明 {OutputValidation.MaxRules} 条。"));
    }

    [Fact(DisplayName = "表达式深度超过上限被拒绝")]
    public void ExpressionDeeperThanTheLimitIsRejected()
    {
        OutputExpression expression = Port(Text);
        for (int index = 0; index < OutputValidation.MaxExpressionDepth; index++)
        {
            expression = new OutputExpression.Negation(expression);
        }

        AssertErrors(
            Errors(Executable(new OutputValidation([Rule("成稿", expression)]))),
            ExpectedError.Node(
                FlowName,
                ExecutableLabel,
                $"输出校验规则 成稿 的表达式嵌套超过 {OutputValidation.MaxExpressionDepth} 层。"));
    }

    [Fact(DisplayName = "深度在上限之内的表达式被接受")]
    public void ExpressionAtTheLimitIsAccepted()
    {
        OutputExpression expression = Port(Text);
        for (int index = 0; index < OutputValidation.MaxExpressionDepth - 1; index++)
        {
            expression = new OutputExpression.Negation(expression);
        }

        Assert.Empty(Errors(Executable(new OutputValidation([Rule("成稿", expression)]))));
    }

    [Fact(DisplayName = "单项子表达式数量超过上限被拒绝")]
    public void OperandsAboveTheLimitAreRejected()
    {
        OutputExpression[] operands =
        [
            .. Enumerable.Range(0, OutputValidation.MaxOperands + 1).Select(_ => Port(Text)),
        ];

        AssertErrors(
            Errors(Executable(new OutputValidation([Rule("成稿", new OutputExpression.All(operands))]))),
            ExpectedError.Node(FlowName, ExecutableLabel, $"输出校验规则 成稿 的 All 子表达式最多 {OutputValidation.MaxOperands} 个。"));
    }

    [Fact(DisplayName = "子表达式数量在上限之内被接受")]
    public void OperandsAtTheLimitAreAccepted()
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
        NodeSpec.Define(new NodeName(ExecutableLabel)) with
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

    private static IReadOnlyList<Error> Errors(NodeSpec node)
    {
        NodeValidationErrors errors = NodeValidationErrors.Flow(FlowName, node.Label.Value);
        node.CheckOutputValidation(errors.Fail);

        return errors.Errors;
    }
}
