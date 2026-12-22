using ErrorOr;
using Kuroe.FlowDescription.Compilation.Description;
using Kuroe.FlowDescription.Compilation.NodeType;
using Kuroe.FlowDescription.Compilation.Contract.NodeType;
using Kuroe.FlowDescription.Description.Contract;
using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.FlowDescription.Definition.Contract.PortContract;
using Kuroe.FlowDescription.Definition.Contract.Validation;
using Kuroe.Host.Ability.Node.Container;
using Kuroe.Kernel.TaskModel.Contract;
using Xunit;
using static Kuroe.TestSupport.ErrorAssertions;

namespace Kuroe.FlowDescription.Compilation.Tests.Description;

/// <summary>输出校验规则的描述到定义映射：五类表达式与状态、比较词、提示文本原样进入执行配置，
/// 容器写规则在构造阶段按节点作用域拒绝，引用条目结构上不承载规则。</summary>
public sealed class FlowModelBuilderOutputValidationTests
{
    private static readonly NodeKind Writable = new("Writable");

    [Fact(DisplayName = "规则表按五类表达式映射进执行配置")]
    public void RulesMapIntoTheExecutionConfig()
    {
        NodeDefinitionDescription document = Node("写作") with
        {
            Outputs =
            [
                new PortDescription("正文"),
                new PortDescription("结论", "Signal"),
            ],
            OutputValidation = new OutputValidationDescription(
            [
                new OutputRuleDescription(
                    "成稿",
                    new OutputExpressionDescription.All(
                    [
                        new OutputExpressionDescription.Port("正文"),
                        new OutputExpressionDescription.Negation(
                            new OutputExpressionDescription.Port("结论", TriggerStateDescription.Unfired)),
                        new OutputExpressionDescription.Count(
                            [
                                new OutputExpressionDescription.Port("正文"),
                                new OutputExpressionDescription.Any([new OutputExpressionDescription.Port("结论")]),
                            ],
                            OutputComparisonDescription.AtMost,
                            2),
                    ]),
                    "正文与结论至少交回一项"),
            ]),
        };

        OutputValidation validation = Assert.IsType<OutputValidation>(Build(document).Spec?.OutputValidation);
        OutputRule rule = Assert.Single(validation.Rules);
        Assert.Equal("成稿", rule.Name);
        Assert.Equal("正文与结论至少交回一项", rule.Message);

        OutputExpression.All all = Assert.IsType<OutputExpression.All>(rule.Expression);
        Assert.Equal(3, all.Operands.Count);
        Assert.Equal(new OutputExpression.Port(new PortName("正文")), all.Operands[0]);

        OutputExpression.Negation not = Assert.IsType<OutputExpression.Negation>(all.Operands[1]);
        Assert.Equal(
            new OutputExpression.Port(new PortName("结论"), TriggerState.Unfired),
            not.Operand);

        OutputExpression.Count count = Assert.IsType<OutputExpression.Count>(all.Operands[2]);
        Assert.Equal(OutputComparison.AtMost, count.Comparison);
        Assert.Equal(2, count.Value);
        Assert.Equal(2, count.Operands.Count);
        Assert.IsType<OutputExpression.Any>(count.Operands[1]);
    }

    [Theory(DisplayName = "端口触发状态描述双向映射到执行侧状态")]
    [InlineData(TriggerStateDescription.Fired, TriggerState.Fired)]
    [InlineData(TriggerStateDescription.Unfired, TriggerState.Unfired)]
    public void PortStateMapsBothWays(TriggerStateDescription description, TriggerState expected)
    {
        NodeDefinitionDescription document = Node("写作") with
        {
            Outputs = [new PortDescription("正文")],
            OutputValidation = Rules(new OutputExpressionDescription.Port("正文", description)),
        };

        OutputValidation validation = Assert.IsType<OutputValidation>(Build(document).Spec?.OutputValidation);
        OutputExpression.Port port = Assert.IsType<OutputExpression.Port>(Assert.Single(validation.Rules).Expression);
        Assert.Equal(expected, port.State);
    }

    [Theory(DisplayName = "比较词描述双向映射到执行侧比较")]
    [InlineData(OutputComparisonDescription.AtLeast, OutputComparison.AtLeast)]
    [InlineData(OutputComparisonDescription.AtMost, OutputComparison.AtMost)]
    [InlineData(OutputComparisonDescription.Exactly, OutputComparison.Exactly)]
    public void ComparisonWordMapsBothWays(OutputComparisonDescription description, OutputComparison expected)
    {
        NodeDefinitionDescription document = Node("写作") with
        {
            Outputs = [new PortDescription("正文")],
            OutputValidation = Rules(new OutputExpressionDescription.Count(
                [new OutputExpressionDescription.Port("正文")],
                description,
                1)),
        };

        OutputValidation validation = Assert.IsType<OutputValidation>(Build(document).Spec?.OutputValidation);
        OutputExpression.Count count = Assert.IsType<OutputExpression.Count>(Assert.Single(validation.Rules).Expression);
        Assert.Equal(expected, count.Comparison);
        Assert.Equal(1, count.Value);
    }

    [Fact(DisplayName = "没有规则表时执行配置不带规则")]
    public void DefinitionWithoutRulesHasNoValidation() =>
        Assert.Null(Build(Node("写作")).Spec?.OutputValidation);

    [Fact(DisplayName = "空规则表按没有规则处理")]
    public void EmptyRuleTableBecomesNoValidation() =>
        Assert.Null(Build(Node("写作") with { OutputValidation = new OutputValidationDescription([]) })
            .Spec?.OutputValidation);

    [Fact(DisplayName = "容器写规则按节点作用域拒绝")]
    public void ContainerRulesAreRejectedInTheNodeScope()
    {
        NodeDefinitionDescription container = new()
        {
            Name = "整体",
            Kind = ContainerNodeTypes.Name.Value,
            Nodes = [Node("写作")],
            OutputValidation = Rules(new OutputExpressionDescription.Port("正文")),
        };

        ErrorOr<IReadOnlyList<NodeSpec>> built = new FlowModelBuilder(Types()).BuildLibrary([container]);

        AssertErrorsAt(
            built.ErrorsOrEmptyList,
            ExpectedError.Library("整体", "容器节点不是执行节点，不能声明输出校验规则。"));
    }

    [Fact(DisplayName = "引用条目不承载规则")]
    public void ReferenceEntriesCarryNoRules()
    {
        NodeSpec reference = NodeSpec.Reference(new NodeLabel("副本"), new NodeName("写作"));

        Assert.Null(reference.Spec);
        Assert.Null(reference.Type);
    }

    [Fact(DisplayName = "含 at 的端口名被拒绝")]
    public void PortNameWithAtIsRejected()
    {
        NodeDefinitionDescription document = Node("写作") with
        {
            OutputValidation = Rules(new OutputExpressionDescription.Port("正文@结论")),
        };

        ErrorOr<IReadOnlyList<NodeSpec>> built = new FlowModelBuilder(Types()).BuildLibrary([document]);

        AssertErrorsAt(
            built.ErrorsOrEmptyList,
            ExpectedError.Library("写作", "输出校验规则 成稿 的端口名 正文@结论 不能为空或含 @。"));
    }

    private static NodeSpec Build(NodeDefinitionDescription document)
    {
        ErrorOr<IReadOnlyList<NodeSpec>> built = new FlowModelBuilder(Types()).BuildLibrary([document]);

        Assert.False(built.IsError, string.Join("；", built.ErrorsOrEmptyList.Select(error => error.Description)));

        return Assert.Single(built.Value);
    }

    /// <summary>派发执行的测试节点定义。</summary>
    private static NodeDefinitionDescription Node(string name) => new()
    {
        Name = name,
        Kind = Writable.Value,
    };

    private static OutputValidationDescription Rules(OutputExpressionDescription expression) =>
        new([new OutputRuleDescription("成稿", expression)]);

    /// <summary>容器与测试执行类型的注册表。</summary>
    private static NodeTypeDescriptionRegistry Types()
    {
        NodeTypeDescriptionRegistry types = new();
        ContainerNodeTypeDescriptions.RegisterInto(types);
        types.Register(new WritableDescription());

        return types;
    }

    /// <summary>派发执行的测试类型描述：端口类型取值域与执行节点一致，无类型专属字段。</summary>
    private sealed class WritableDescription : INodeTypeDescription
    {
        private static readonly NodeTypeShape DeclaredShape = new()
        {
            DispatchesExecutions = true,
            InputTypes = [PortTypes.Text, PortTypes.Context, PortTypes.Signal],
            OutputTypes = [PortTypes.Text, PortTypes.Context, PortTypes.Signal],
        };

        public NodeKind Kind => Writable;

        public NodeTypeShape Shape => DeclaredShape;

        public IReadOnlyList<ParameterField> Fields => [];

        public INodeType Read(IParameterReader values, ValidationMessageHandler fail) => new WritableType();

        private sealed class WritableType : INodeType
        {
            public NodeKind Kind => Writable;

            public NodeTypeShape Shape => DeclaredShape;
        }
    }
}