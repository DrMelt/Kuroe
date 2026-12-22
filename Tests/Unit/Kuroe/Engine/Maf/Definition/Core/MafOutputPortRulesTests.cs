using ErrorOr;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Request;
using Kuroe.Kernel.Execution.Contract.Rule;
using Kuroe.Kernel.Execution.Contract.Runtime;
using Kuroe.Kernel.TaskModel.Contract;
using Kuroe.TestSupport;
using Xunit;
using static Kuroe.TestSupport.ErrorAssertions;

namespace Kuroe.Maf.Definition.Tests;

/// <summary>输出端口计划的可执行端口口径：只排除装配期固定常量端口，动态端口与运行期常量端口都由执行产出；
/// 规则引用的端口必须落在可执行端口集合内。</summary>
public sealed class MafOutputPortRulesTests
{
    private static readonly PortName Dynamic = new("正文");
    private static readonly PortName Runtime = new("计划");
    private static readonly PortName Fixed = new("固定");

    [Fact(DisplayName = "可执行端口排除固定常量端口")]
    public void ExecutablePortsExcludeFixedConstants()
    {
        IReadOnlyList<MafOutputPort> ports = Ports();

        Assert.Equal([Dynamic, Runtime], ports.ExecutablePorts().Select(port => port.Name));
        Assert.True(ports[2].IsFixedConstant());
        Assert.False(ports[0].IsFixedConstant());
        Assert.False(ports[1].IsFixedConstant());
    }

    [Fact(DisplayName = "运行期常量端口仍由执行产出")]
    public void ARuntimeConstantIsStillExecutable()
    {
        MafOutputPort runtime = new(Runtime, ExecutionPortKind.Text) { Constant = true };

        Assert.False(runtime.IsFixedConstant());
        Assert.Equal([Runtime], new List<MafOutputPort> { runtime }.ExecutablePorts().Select(port => port.Name));
    }

    [Fact(DisplayName = "规则引用的端口都落在可执行端口集合内")]
    public void RulePortsStayInsideExecutablePorts()
    {
        ExecutionRuleTable rules = Rules(
            new ExecutionExpression.All([
                new ExecutionExpression.Port(new ExecutionPortName(Dynamic.Value)),
                new ExecutionExpression.Negation(new ExecutionExpression.Port(new ExecutionPortName(Runtime.Value))),
            ]));

        Assert.Empty(Ports().UnproducedPorts(rules));
        Assert.Equal([Dynamic, Runtime], MafOutputPortRules.ReferencedPorts(rules));
    }

    [Fact(DisplayName = "规则引用固定常量端口时报告不可产出")]
    public void ARuleReferencingAFixedConstantIsReported()
    {
        ExecutionRuleTable rules = Rules(new ExecutionExpression.Port(new ExecutionPortName(Fixed.Value)));

        Assert.Equal([Fixed], Ports().UnproducedPorts(rules));
    }

    [Fact(DisplayName = "没有规则时不报告端口")]
    public void WithoutRulesNoPortIsReported()
    {
        Assert.Empty(Ports().UnproducedPorts(null));
        Assert.Empty(MafOutputPortRules.ReferencedPorts(null));
    }

    [Fact(DisplayName = "定义校验拒绝引用固定常量端口的规则")]
    public void DefinitionValidationRejectsARuleOnAFixedConstant()
    {
        MafStep step = Step(Rules(new ExecutionExpression.Port(new ExecutionPortName(Fixed.Value))));
        MafFlowDefinition flow = new(new FlowName("流程"), [], [step], []);

        AssertErrorsContainAtShown(
            flow.Validate(),
            FlowErrorCodes.FlowComposition,
            ErrorLocation.FlowBody("流程"),
            "不由执行产出的端口「固定」");
    }

    [Fact(DisplayName = "定义校验接受只引用可执行端口的规则")]
    public void DefinitionValidationAcceptsRulesOnExecutablePorts()
    {
        MafStep step = Step(Rules(new ExecutionExpression.All([
            new ExecutionExpression.Port(new ExecutionPortName(Dynamic.Value)),
            new ExecutionExpression.Port(new ExecutionPortName(Runtime.Value)),
        ])));
        MafFlowDefinition flow = new(new FlowName("流程"), [], [step], []);

        Assert.Empty(flow.Validate());
    }

    private static MafStep Step(ExecutionRuleTable rules) =>
        new(
            new MafNodeId("步骤"),
            "步骤",
            [Dynamic, Runtime, Fixed],
            UnusedInvocationFactory.Instance,
            MafUpstreamInputs.Instance)
        {
            OutputPlan = Ports(),
            Rules = rules,
        };

    private static IReadOnlyList<MafOutputPort> Ports() =>
    [
        new(Dynamic, ExecutionPortKind.Text),
        new(Runtime, ExecutionPortKind.Text) { Constant = true },
        new(Fixed, ExecutionPortKind.Text) { Constant = true, Value = "固定值" },
    ];

    private static ExecutionRuleTable Rules(ExecutionExpression expression) =>
        ExecutionRuleTable.Create([new ExecutionRule(new ExecutionRuleName("成稿"), expression)]).Value;

    /// <summary>定义校验不建立执行装配，任何调用都表示测试越界。</summary>
    private sealed class UnusedInvocationFactory : IMafStepInvocationFactory
    {
        internal static UnusedInvocationFactory Instance { get; } = new();

        public ExecutorIdentity Executor => throw new NotSupportedException();

        public ErrorOr<ExecutionInvocation> Create(
            MafNodeId nodeId,
            string model,
            ExecutionParameterContext context) => throw new NotSupportedException();
    }
}