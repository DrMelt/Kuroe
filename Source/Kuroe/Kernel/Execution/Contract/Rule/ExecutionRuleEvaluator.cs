using ErrorOr;
using Kuroe.Kernel.Execution.Contract.ErrorModel;
using Kuroe.Kernel.Execution.Contract.Output;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Request;

namespace Kuroe.Kernel.Execution.Contract.Rule;

/// <summary>执行规则的求值：按本次执行已产出的端口判定规则是否成立。
/// 只看统一已产出视图，不分契约段与执行器段；临时校验跳过引用端口尚未全部产出的规则，
/// 最终校验在这些端口仍缺时按输出不完整报错而不是规则失败。</summary>
public static class ExecutionRuleEvaluator
{
    /// <summary>按执行请求的规则表给出每条规则的判定结果，端口状态只取自统一已产出视图。</summary>
    /// <param name="request">本次执行的请求。</param>
    /// <param name="outputs">本次执行已产出的端口。</param>
    public static IReadOnlyList<ExecutionRuleEvaluation> Inspect(
        ExecutionRequest request,
        ExecutionOutputCache outputs)
    {
        if (request.Rules is not { Rules.Count: > 0 } rules)
        {
            return [];
        }

        IReadOnlyDictionary<ExecutionPortName, ExecutionOutputValue> produced = outputs.Produced;
        List<ExecutionRuleEvaluation> evaluations = [];
        foreach (ExecutionRule rule in rules.Rules)
        {
            List<ExecutionRulePortEvaluation> ports = [];
            foreach (ExecutionPortName name in ExecutionRulePorts.Referenced(rule.Expression))
            {
                ExecutionRulePortState state;
                if (!produced.TryGetValue(name, out ExecutionOutputValue? value))
                {
                    state = ExecutionRulePortState.Missing;
                }
                else
                {
                    state = value.Fires ? ExecutionRulePortState.Fired : ExecutionRulePortState.Unfired;
                }

                ports.Add(new ExecutionRulePortEvaluation(name, state));
            }

            ExecutionRuleOutcome outcome;
            if (ports.Any(port => port.State == ExecutionRulePortState.Missing))
            {
                outcome = ExecutionRuleOutcome.Pending;
            }
            else
            {
                outcome = Holds(rule.Expression, produced)
                    ? ExecutionRuleOutcome.Satisfied
                    : ExecutionRuleOutcome.Violated;
            }

            evaluations.Add(new ExecutionRuleEvaluation(
                rule.Name,
                outcome,
                rule.Message,
                rule.Expression,
                ports));
        }

        return evaluations;
    }

    /// <summary>按执行请求的规则表判定规则，校验阶段决定端口未产出时的处理。</summary>
    public static ErrorOr<Success> Evaluate(
        ExecutionRequest request,
        ExecutionOutputCache outputs,
        ExecutionValidationStage stage)
    {
        List<Error> errors = [];
        foreach (ExecutionRuleEvaluation evaluation in Inspect(request, outputs))
        {
            if (evaluation.Outcome == ExecutionRuleOutcome.Pending)
            {
                if (stage == ExecutionValidationStage.Final)
                {
                    errors.Add(Incomplete(evaluation));
                }

                continue;
            }

            if (evaluation.Outcome == ExecutionRuleOutcome.Violated)
            {
                errors.Add(Failed(evaluation));
            }
        }

        return errors.Count == 0 ? Result.Success : errors;
    }

    /// <summary>判定表达式是否成立。要求触发即已产出且触发，要求不触发即已产出且不触发。</summary>
    private static bool Holds(
        ExecutionExpression expression,
        IReadOnlyDictionary<ExecutionPortName, ExecutionOutputValue> produced) =>
        expression switch
        {
            ExecutionExpression.All all => all.Operands.All(operand => Holds(operand, produced)),
            ExecutionExpression.Any any => any.Operands.Any(operand => Holds(operand, produced)),
            ExecutionExpression.Negation not => !Holds(not.Operand, produced),
            ExecutionExpression.Port port => produced.TryGetValue(port.Name, out ExecutionOutputValue? value)
                && value.Fires == (port.State == ExecutionTriggerState.Fired),
            ExecutionExpression.Count count => Matches(
                count,
                count.Operands.Count(operand => Holds(operand, produced))),
            _ => throw new InvalidOperationException($"不认识的执行规则表达式 {expression.GetType().Name}。"),
        };

    /// <summary>统计出的个数与比较词给定的值比较。</summary>
    private static bool Matches(ExecutionExpression.Count count, int satisfied) =>
        count.Comparison switch
        {
            ExecutionComparison.AtLeast => satisfied >= count.Value,
            ExecutionComparison.AtMost => satisfied <= count.Value,
            ExecutionComparison.Exactly => satisfied == count.Value,
            _ => throw new InvalidOperationException($"不认识的执行规则比较词 {count.Comparison}。"),
        };

    /// <summary>规则不成立：优先使用规则自带的提示文本，并附上引用端口的当前状态。</summary>
    private static Error Failed(ExecutionRuleEvaluation evaluation)
    {
        string message = string.IsNullOrWhiteSpace(evaluation.Message)
            ? string.Empty
            : $"：{evaluation.Message.Trim().TrimEnd('。', '；', ';')}";
        string states = ExecutionRuleText.PortStates(evaluation.Ports);

        return Error.Validation(
            ExecutionErrorCodes.RuleFailed,
            $"执行规则 {evaluation.Name} 不成立{message}。当前端口触发位：{states}。");
    }

    /// <summary>规则引用的端口尚未产出，输出不完整，并附上引用端口的当前状态。</summary>
    private static Error Incomplete(ExecutionRuleEvaluation evaluation) =>
        Error.Validation(
            ExecutionErrorCodes.OutputIncomplete,
            $"执行输出不完整，规则 {evaluation.Name} 引用的端口 {string.Join('、', evaluation.MissingPorts)} 尚未产出。当前端口触发位：{ExecutionRuleText.PortStates(evaluation.Ports)}。");
}