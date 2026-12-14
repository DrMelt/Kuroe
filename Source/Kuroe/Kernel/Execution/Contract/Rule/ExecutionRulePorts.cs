using Kuroe.Kernel.Execution.Contract.PortContract;

namespace Kuroe.Kernel.Execution.Contract.Rule;

/// <summary>规则表达式引用的输出端口：按表达式出现顺序去重。未识别表达式类型时抛出。</summary>
public static class ExecutionRulePorts
{
    /// <summary>一个表达式引用的端口，按出现顺序去重。</summary>
    /// <param name="expression">规则表达式。</param>
    public static IReadOnlyList<ExecutionPortName> Referenced(ExecutionExpression expression)
    {
        List<ExecutionPortName> names = [];
        Collect(expression, names);

        return names;
    }

    /// <summary>规则表引用的端口，按规则声明序与表达式出现顺序去重。</summary>
    /// <param name="rules">规则表，未给出时为空。</param>
    public static IReadOnlyList<ExecutionPortName> Referenced(ExecutionRuleTable? rules)
    {
        if (rules is not { Rules.Count: > 0 } table)
        {
            return [];
        }

        List<ExecutionPortName> names = [];
        foreach (ExecutionRule rule in table.Rules)
        {
            Collect(rule.Expression, names);
        }

        return names;
    }

    /// <summary>递归收集表达式引用的端口。</summary>
    private static void Collect(ExecutionExpression expression, List<ExecutionPortName> names)
    {
        switch (expression)
        {
            case ExecutionExpression.All all:
                Collect(all.Operands, names);
                break;

            case ExecutionExpression.Any any:
                Collect(any.Operands, names);
                break;

            case ExecutionExpression.Negation not:
                Collect(not.Operand, names);
                break;

            case ExecutionExpression.Port port:
                if (!names.Contains(port.Name))
                {
                    names.Add(port.Name);
                }

                break;

            case ExecutionExpression.Count count:
                Collect(count.Operands, names);
                break;

            default:
                throw new InvalidOperationException(
                    $"不认识的执行规则表达式 {expression.GetType().Name}。");
        }
    }

    /// <summary>逐个收集子表达式。</summary>
    private static void Collect(
        IReadOnlyList<ExecutionExpression> operands,
        List<ExecutionPortName> names)
    {
        foreach (ExecutionExpression operand in operands)
        {
            Collect(operand, names);
        }
    }
}