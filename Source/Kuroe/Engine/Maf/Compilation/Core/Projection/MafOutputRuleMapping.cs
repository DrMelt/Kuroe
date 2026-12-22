using ErrorOr;
using Kuroe.FlowDescription.Definition.Contract.Node;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Rule;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Maf.Compilation.Projection;

/// <summary>定义层的输出校验规则到执行共享层规则表的映射：规则名与提示文本原样保留，
/// 表达式按五类形状递归映射，端口名、触发状态与比较词逐项对应。
/// 规则表自身的不变量由 <see cref="ExecutionRuleTable.Create"/> 校验，非法规则转成流程诊断，
/// 映射不引入新的异常路径。规则引用的端口必然落在本步骤可交回的输出端口集合内，这一点由定义层校验保证。</summary>
internal static class MafOutputRuleMapping
{
    /// <summary>把节点声明的输出校验规则映射为执行规则表，未声明规则或规则为空时为空。</summary>
    /// <param name="validation">节点声明的输出校验规则表，未声明时为空。</param>
    /// <param name="flow">流程名，进入诊断。</param>
    internal static ErrorOr<ExecutionRuleTable?> ToExecutionRules(OutputValidation? validation, string flow)
    {
        if (validation is not { Rules.Count: > 0 } declared)
        {
            return (ExecutionRuleTable?)null;
        }

        List<Error> errors = [];
        List<ExecutionRule> rules = [];
        foreach (OutputRule rule in declared.Rules)
        {
            if (ToExpression(rule.Expression, flow, errors) is { } expression)
            {
                rules.Add(new ExecutionRule(new ExecutionRuleName(rule.Name), expression, rule.Message));
            }
        }

        if (errors.Count > 0)
        {
            return errors;
        }

        ErrorOr<ExecutionRuleTable> created = ExecutionRuleTable.Create(rules);
        if (created.IsError)
        {
            List<Error> invalid =
            [
                .. created.ErrorsOrEmptyList.Select(error => FlowErrors.Body(flow, error.Description)),
            ];

            return invalid;
        }

        return (ExecutionRuleTable?)created.Value;
    }

    /// <summary>一条表达式：五类形状递归映射，端口名转为执行端口名。未识别的取值记为诊断并给出空结果。</summary>
    private static ExecutionExpression? ToExpression(
        OutputExpression expression,
        string flow,
        List<Error> errors) =>
        expression switch
        {
            OutputExpression.All all => new ExecutionExpression.All(ToOperands(all.Operands, flow, errors)),
            OutputExpression.Any any => new ExecutionExpression.Any(ToOperands(any.Operands, flow, errors)),
            OutputExpression.Negation not => ToExpression(not.Operand, flow, errors) is { } operand
                ? new ExecutionExpression.Negation(operand)
                : null,
            OutputExpression.Port port => ToState(port.State, flow, errors) is { } state
                ? new ExecutionExpression.Port(new ExecutionPortName(port.Name.Value), state)
                : null,
            OutputExpression.Count count => ToComparison(count.Comparison, flow, errors) is { } comparison
                ? new ExecutionExpression.Count(ToOperands(count.Operands, flow, errors), comparison, count.Value)
                : null,
            _ => Unrecognized(expression, flow, errors),
        };

    /// <summary>子表达式按原顺序逐项映射，未识别的表达式记为诊断并跳过。</summary>
    private static List<ExecutionExpression> ToOperands(
        IReadOnlyList<OutputExpression> operands,
        string flow,
        List<Error> errors)
    {
        List<ExecutionExpression> mapped = [];
        foreach (OutputExpression operand in operands)
        {
            if (ToExpression(operand, flow, errors) is { } expression)
            {
                mapped.Add(expression);
            }
        }

        return mapped;
    }

    /// <summary>触发状态逐项对应。</summary>
    private static ExecutionTriggerState? ToState(
        TriggerState state,
        string flow,
        List<Error> errors) =>
        state switch
        {
            TriggerState.Fired => ExecutionTriggerState.Fired,
            TriggerState.Unfired => ExecutionTriggerState.Unfired,
            _ => UnrecognizedState(state, flow, errors),
        };

    /// <summary>比较词逐项对应。</summary>
    private static ExecutionComparison? ToComparison(
        OutputComparison comparison,
        string flow,
        List<Error> errors) =>
        comparison switch
        {
            OutputComparison.AtLeast => ExecutionComparison.AtLeast,
            OutputComparison.AtMost => ExecutionComparison.AtMost,
            OutputComparison.Exactly => ExecutionComparison.Exactly,
            _ => UnrecognizedComparison(comparison, flow, errors),
        };

    private static ExecutionExpression? Unrecognized(
        OutputExpression expression,
        string flow,
        List<Error> errors)
    {
        errors.Add(FlowErrors.Body(flow,
            $"输出校验表达式 {expression.GetType().Name} 不能装配到 MAF 步骤。"));

        return null;
    }

    private static ExecutionTriggerState? UnrecognizedState(
        TriggerState state,
        string flow,
        List<Error> errors)
    {
        errors.Add(FlowErrors.Body(flow, $"输出校验的触发状态 {state} 不能装配到 MAF 步骤。"));

        return null;
    }

    private static ExecutionComparison? UnrecognizedComparison(
        OutputComparison comparison,
        string flow,
        List<Error> errors)
    {
        errors.Add(FlowErrors.Body(flow, $"输出校验的比较词 {comparison} 不能装配到 MAF 步骤。"));

        return null;
    }
}