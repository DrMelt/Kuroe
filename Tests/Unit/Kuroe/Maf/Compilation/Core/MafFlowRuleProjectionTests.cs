using ErrorOr;
using Kuroe.FlowDescription.Compilation;
using Kuroe.FlowDescription.Compilation.Library;
using Kuroe.FlowDescription.Description.Shared;
using Kuroe.FlowDescription.Semantics;
using Kuroe.Host.Ability.Node.Approval;
using Kuroe.Host.Ability.Node.Input;
using Kuroe.Host.Ability.Node.Llm;
using Kuroe.Host.FlowIntegration.GraphFlow.NodeExecution;
using Kuroe.Kernel.Execution.Shared.Rules;
using Kuroe.Kernel.Tasks.Shared;
using Kuroe.Maf.Definition;
using Kuroe.TestSupport;
using Xunit;

namespace Kuroe.Maf.Compilation.Tests;

/// <summary>MAF 投影把节点声明的输出校验规则带进步骤：规则表随步骤定义，规则变化改变定义指纹，
/// 规则引用不可交回的端口时装配给出诊断。</summary>
public sealed class MafFlowRuleProjectionTests
{
    private static readonly PortName Goal = new("目标");
    private static readonly PortName Result = new("结果");

    [Fact(DisplayName = "步骤携带节点声明的规则")]
    public void A_step_carries_the_declared_rules()
    {
        MafStep step = Assert.Single(Assembled(Port(Result, message: "结果必须交回")).Steps);

        ExecutionRuleTable rules = Assert.IsType<ExecutionRuleTable>(step.Rules);
        ExecutionRule rule = Assert.Single(rules.Rules);
        Assert.Equal("成稿", rule.Name.Value);
        Assert.Equal("结果必须交回", rule.Message);
        ExecutionExpression.Port port = Assert.IsType<ExecutionExpression.Port>(rule.Expression);
        Assert.Equal(Result.Value, port.Name.Value);
        Assert.Equal(ExecutionTriggerState.Fired, port.State);
    }

    [Fact(DisplayName = "未声明规则的步骤不带规则")]
    public void A_step_without_rules_carries_none() =>
        Assert.Null(Assert.Single(Assembled(null).Steps).Rules);

    [Fact(DisplayName = "规则提示文本变化改变定义指纹")]
    public void A_message_change_changes_the_fingerprint()
    {
        MafFlowDefinition plain = Assembled(Port(Result));
        MafFlowDefinition messaged = Assembled(Port(Result, message: "结果必须交回"));

        Assert.NotEqual(plain.Fingerprint, messaged.Fingerprint);
    }

    [Fact(DisplayName = "规则名变化改变定义指纹")]
    public void A_rule_name_change_changes_the_fingerprint()
    {
        MafFlowDefinition plain = Assembled(Port(Result));
        MafFlowDefinition renamed = Assembled(Port(Result, name: "定稿"));

        Assert.NotEqual(plain.Fingerprint, renamed.Fingerprint);
    }

    [Fact(DisplayName = "表达式形状变化改变定义指纹")]
    public void An_expression_shape_change_changes_the_fingerprint()
    {
        MafFlowDefinition simple = Assembled(Port(Result));
        MafFlowDefinition negated = Assembled(
            new OutputRuleDescription("成稿", new OutputExpressionDescription.Not(
                new OutputExpressionDescription.Port(Result.Value))));
        MafFlowDefinition unfired = Assembled(
            new OutputRuleDescription("成稿", new OutputExpressionDescription.Port(
                Result.Value,
                TriggerStateDescription.Unfired)));
        MafFlowDefinition added = Assembled(
            new OutputRuleDescription("补充", new OutputExpressionDescription.Port(Result.Value)));

        Assert.NotEqual(simple.Fingerprint, negated.Fingerprint);
        Assert.NotEqual(simple.Fingerprint, unfired.Fingerprint);
        Assert.NotEqual(negated.Fingerprint, unfired.Fingerprint);
        Assert.NotEqual(simple.Fingerprint, added.Fingerprint);
    }

    [Fact(DisplayName = "同一规则重复装配得到同一份规则与指纹")]
    public void The_same_rules_rebuild_identically()
    {
        MafFlowDefinition first = Assembled(Port(Result, message: "结果必须交回"));
        MafFlowDefinition second = Assembled(Port(Result, message: "结果必须交回"));

        Assert.Equal(first.Fingerprint, second.Fingerprint);
        Assert.Equal(
            Assert.IsType<ExecutionRuleTable>(first.Steps[0].Rules).Rules.Select(rule => rule.Name.Value),
            Assert.IsType<ExecutionRuleTable>(second.Steps[0].Rules).Rules.Select(rule => rule.Name.Value));
    }

    [Fact(DisplayName = "规则引用不是可交回端口的名称时装配给出诊断")]
    public void A_rule_referencing_a_non_submittable_port_is_rejected()
    {
        ErrorOr<IReadOnlyList<MafFlowDefinition>> assembled = Assemble(
            new OutputRuleDescription("成稿", new OutputExpressionDescription.Port("缺失")));

        Assert.True(assembled.IsError);
        Assert.Contains(
            assembled.ErrorsOrEmptyList,
            error => error.Description.Contains("不是可交回的输出端口", StringComparison.Ordinal));
    }

    private static MafFlowDefinition Assembled(OutputRuleDescription? rule) =>
        Assert.Single(Assemble(rule).Value);

    private static OutputRuleDescription Port(
        PortName port,
        string name = "成稿",
        string? message = null) =>
        new(name, new OutputExpressionDescription.Port(port.Value), message);

    private static ErrorOr<IReadOnlyList<MafFlowDefinition>> Assemble(OutputRuleDescription? rule)
    {
        FlowDescriptionSet document = new(
            [],
            [
                new FlowEntry("规则", null, [GoalPort(), ModelPort()], new NodeDefinitionDescription
                {
                    Name = "整体",
                    Kind = "Container",
                    Inputs = [GoalInput(), ModelInput()],
                    Bindings = ModelBinding(),
                    Nodes =
                    [
                        new NodeDefinitionDescription
                        {
                            Name = "写作",
                            Kind = "Llm",
                            Inputs = [GoalInput(), ModelInput()],
                            Bindings = ModelBinding(),
                            Outputs = [new PortDescription(Result.Value, "Text")],
                            OutputValidation = rule is null
                                ? null
                                : new OutputValidationDescription([rule]),
                        },
                    ],
                }),
            ]);

        FlowDescriptionCompiler compiler = new(
            TestTypeFiles.Registry(),
            new NodeLibraryExpander(),
            new FlowSemanticsAnalyzer());
        MafNodeExecutions executions = new();
        executions.Register(LlmNodeTypes.Name, type => LlmNodeExecution.Bind(type, TestTypeFiles.Runners));
        executions.Register(InputNodeTypes.Name, type => InputNodeExecution.Bind(type, TestTypeFiles.Runners));
        executions.Register(ApprovalNodeTypes.Name, type => ApprovalNodeExecution.Bind(type, TestTypeFiles.Runners));

        return new MafFlowAssembler(compiler, executions).Assemble(LlmTestDefaults.Apply(document));
    }

    private static PortDescription GoalPort() =>
        new(Goal.Value, "Text", PortModeDescription.Constant);

    private static PortDescription ModelPort() =>
        new(MafFlowDefinition.ModelPort.Value, "Text", PortModeDescription.Constant);

    private static InputPortDescription GoalInput() =>
        new(Goal.Value, "Text");

    private static InputPortDescription ModelInput() =>
        new(MafFlowDefinition.ModelPort.Value, "Text");

    private static Dictionary<string, string> ModelBinding() =>
        new()
        {
            [Goal.Value] = $"@{Goal.Value}",
            [MafFlowDefinition.ModelPort.Value] = $"@{MafFlowDefinition.ModelPort.Value}",
        };
}