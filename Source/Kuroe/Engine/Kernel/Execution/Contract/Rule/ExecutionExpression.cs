using Kuroe.Kernel.Execution.Contract.PortContract;

namespace Kuroe.Kernel.Execution.Contract.Rule;

/// <summary>执行规则的表达式：按输出端口的触发状态判定规则是否成立。
/// 规则要求成立的条件本身就是表达式，需要前置条件时写成 <c>Any[Not(When), Assert]</c>，省略前置条件即恒成立。</summary>
public abstract record ExecutionExpression
{
    /// <summary>全部子表达式成立。</summary>
    /// <param name="Operands">子表达式，至少一个。</param>
    public sealed record All(IReadOnlyList<ExecutionExpression> Operands) : ExecutionExpression;

    /// <summary>任一子表达式成立。</summary>
    /// <param name="Operands">子表达式，至少一个。</param>
    public sealed record Any(IReadOnlyList<ExecutionExpression> Operands) : ExecutionExpression;

    /// <summary>子表达式不成立。</summary>
    /// <param name="Operand">被否定的表达式。</param>
    public sealed record Negation(ExecutionExpression Operand) : ExecutionExpression;

    /// <summary>一个输出端口的触发状态。</summary>
    /// <param name="Name">输出端口名。</param>
    /// <param name="State">要求的触发状态，未写时按 <see cref="ExecutionTriggerState.Fired"/>。</param>
    public sealed record Port(
        ExecutionPortName Name,
        ExecutionTriggerState State = ExecutionTriggerState.Fired) : ExecutionExpression;

    /// <summary>成立的子表达式个数与给定值比较。</summary>
    /// <param name="Operands">参与统计的子表达式，至少一个。</param>
    /// <param name="Comparison">统计结果的比较词。</param>
    /// <param name="Value">比较的给定值。</param>
    public sealed record Count(
        IReadOnlyList<ExecutionExpression> Operands,
        ExecutionComparison Comparison,
        int Value) : ExecutionExpression;
}