using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Rule;

namespace Kuroe.Flow.Graph.Contract.RuntimeGraph.Execution;

/// <summary>定义层的输出校验规则到执行共享层规则表的映射：规则名与提示文本原样保留，
/// 表达式按五类形状递归映射，端口名、触发状态与比较词逐项对应。
/// 规则名非空白且表内唯一由定义层校验保证，映射不再重复判定；规则表自身的不变量仍由表建立时校验。</summary>
public static class OutputRuleMapping
{
    /// <summary>把节点声明的输出校验规则映射为执行规则表，未声明规则或规则为空时为空。</summary>
    public static ExecutionRuleTable? ToExecutionRules(OutputValidation? validation) =>
        validation is { Rules.Count: > 0 } declared
            ? new ExecutionRuleTable([.. declared.Rules.Select(ToExecutionRule)])
            : null;

    /// <summary>一条规则：规则名、表达式与提示文本逐项对应。</summary>
    private static ExecutionRule ToExecutionRule(OutputRule rule) =>
        new(new ExecutionRuleName(rule.Name), ToExecutionExpression(rule.Expression), rule.Message);

    /// <summary>一条表达式：五类形状递归映射，端口名转为执行端口名。</summary>
    private static ExecutionExpression ToExecutionExpression(OutputExpression expression) =>
        expression switch
        {
            OutputExpression.All all => new ExecutionExpression.All(Operands(all.Operands)),
            OutputExpression.Any any => new ExecutionExpression.Any(Operands(any.Operands)),
            OutputExpression.Negation not => new ExecutionExpression.Negation(ToExecutionExpression(not.Operand)),
            OutputExpression.Port port => new ExecutionExpression.Port(
                new ExecutionPortName(port.Name.Value),
                ToTriggerState(port.State)),
            OutputExpression.Count count => new ExecutionExpression.Count(
                Operands(count.Operands),
                ToComparison(count.Comparison),
                count.Value),
            _ => throw new InvalidOperationException($"不认识的输出校验表达式 {expression.GetType().Name}。"),
        };

    /// <summary>子表达式按原顺序逐项映射。</summary>
    private static List<ExecutionExpression> Operands(IReadOnlyList<OutputExpression> operands) =>
        [.. operands.Select(ToExecutionExpression)];

    private static ExecutionTriggerState ToTriggerState(TriggerState state) => state switch
    {
        TriggerState.Fired => ExecutionTriggerState.Fired,
        TriggerState.Unfired => ExecutionTriggerState.Unfired,
        _ => throw new InvalidOperationException($"不认识的触发状态取值 {state}。"),
    };

    private static ExecutionComparison ToComparison(OutputComparison comparison) => comparison switch
    {
        OutputComparison.AtLeast => ExecutionComparison.AtLeast,
        OutputComparison.AtMost => ExecutionComparison.AtMost,
        OutputComparison.Exactly => ExecutionComparison.Exactly,
        _ => throw new InvalidOperationException($"不认识的比较词取值 {comparison}。"),
    };
}