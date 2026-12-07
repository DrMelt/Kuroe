using ErrorOr;
using Kuroe.Kernel.Execution.Shared.Errors;
using Kuroe.Kernel.Execution.Shared.Output;
using Kuroe.Kernel.Execution.Shared.Ports;
using Kuroe.Kernel.Execution.Shared.Request;

namespace Kuroe.Kernel.Execution.Shared.Rules;

/// <summary>执行规则的求值：按本次执行已产出的端口判定规则是否成立。
/// 只看统一已产出视图，不分契约段与执行器段；临时校验跳过引用端口尚未全部产出的规则，
/// 最终校验在这些端口仍缺时按输出不完整报错而不是规则失败。</summary>
public static class ExecutionRuleEvaluator
{
    /// <summary>按执行请求的规则表判定规则，校验阶段决定端口未产出时的处理。</summary>
    public static ErrorOr<Success> Evaluate(
        ExecutionRequest request,
        ExecutionOutputCache outputs,
        ExecutionValidationStage stage)
    {
        if (request.Rules is not { Rules.Count: > 0 } rules)
        {
            return Result.Success;
        }

        IReadOnlyDictionary<ExecutionPortName, ExecutionOutputValue> produced = outputs.Produced;
        List<Error> errors = [];
        foreach (ExecutionRule rule in rules.Rules)
        {
            if (MissingPorts(rule.Expression, produced) is { Count: > 0 } missing)
            {
                if (stage == ExecutionValidationStage.Final)
                {
                    errors.Add(Incomplete(rule, missing));
                }

                continue;
            }

            if (!Holds(rule.Expression, produced))
            {
                errors.Add(Failed(rule));
            }
        }

        return errors.Count == 0 ? Result.Success : errors;
    }

    /// <summary>规则引用而本次尚未产出的端口，按表达式出现顺序去重。</summary>
    private static List<ExecutionPortName> MissingPorts(
        ExecutionExpression expression,
        IReadOnlyDictionary<ExecutionPortName, ExecutionOutputValue> produced)
    {
        List<ExecutionPortName> missing = [];
        Collect(expression);
        return missing;

        void Collect(ExecutionExpression current)
        {
            switch (current)
            {
                case ExecutionExpression.All all:
                    CollectAll(all.Operands);
                    break;

                case ExecutionExpression.Any any:
                    CollectAll(any.Operands);
                    break;

                case ExecutionExpression.Not not:
                    Collect(not.Operand);
                    break;

                case ExecutionExpression.Port port when !produced.ContainsKey(port.Name) && !missing.Contains(port.Name):
                    missing.Add(port.Name);
                    break;

                case ExecutionExpression.Count count:
                    CollectAll(count.Operands);
                    break;
            }
        }

        void CollectAll(IReadOnlyList<ExecutionExpression> operands)
        {
            foreach (ExecutionExpression operand in operands)
            {
                Collect(operand);
            }
        }
    }

    /// <summary>判定表达式是否成立。要求触发即已产出且触发，要求不触发即已产出且不触发。</summary>
    private static bool Holds(
        ExecutionExpression expression,
        IReadOnlyDictionary<ExecutionPortName, ExecutionOutputValue> produced) =>
        expression switch
        {
            ExecutionExpression.All all => all.Operands.All(operand => Holds(operand, produced)),
            ExecutionExpression.Any any => any.Operands.Any(operand => Holds(operand, produced)),
            ExecutionExpression.Not not => !Holds(not.Operand, produced),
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

    /// <summary>规则不成立：优先使用规则自带的提示文本。</summary>
    private static Error Failed(ExecutionRule rule) =>
        Error.Validation(
            ExecutionErrorCodes.RuleFailed,
            string.IsNullOrWhiteSpace(rule.Message)
                ? $"执行规则 {rule.Name} 不成立。"
                : $"执行规则 {rule.Name} 不成立：{rule.Message}");

    /// <summary>规则引用的端口尚未产出，输出不完整。</summary>
    private static Error Incomplete(ExecutionRule rule, IReadOnlyList<ExecutionPortName> missing) =>
        Error.Validation(
            ExecutionErrorCodes.OutputIncomplete,
            $"执行输出不完整，规则 {rule.Name} 引用的端口 {string.Join('、', missing)} 尚未产出。");
}