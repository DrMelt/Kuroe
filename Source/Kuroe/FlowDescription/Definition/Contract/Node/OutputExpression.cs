using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.FlowDescription.Definition.Contract.Node;

/// <summary>输出校验的表达式：按输出端口的触发状态判定规则是否成立。
/// 组合式只有求值含义，不承载端口声明与运行期状态。</summary>
public abstract record OutputExpression
{
    /// <summary>全部子表达式成立。</summary>
    /// <param name="Operands">子表达式，至少一个。</param>
    public sealed record All(IReadOnlyList<OutputExpression> Operands) : OutputExpression;

    /// <summary>任一子表达式成立。</summary>
    /// <param name="Operands">子表达式，至少一个。</param>
    public sealed record Any(IReadOnlyList<OutputExpression> Operands) : OutputExpression;

    /// <summary>子表达式不成立。</summary>
    /// <param name="Operand">被否定的表达式。</param>
    public sealed record Negation(OutputExpression Operand) : OutputExpression;

    /// <summary>一个输出端口的触发状态。</summary>
    /// <param name="Name">输出端口名，指向本节点声明的输出端口。</param>
    /// <param name="State">要求的状态，未写时按 <see cref="TriggerState.Fired"/>。</param>
    public sealed record Port(PortName Name, TriggerState State = TriggerState.Fired) : OutputExpression;

    /// <summary>成立的子表达式个数与给定值比较。</summary>
    /// <param name="Operands">参与统计的子表达式，至少一个。</param>
    /// <param name="Comparison">统计结果的比较词。</param>
    /// <param name="Value">比较的给定值，非负且在子表达式个数之内。</param>
    public sealed record Count(
        IReadOnlyList<OutputExpression> Operands,
        OutputComparison Comparison,
        int Value) : OutputExpression;
}