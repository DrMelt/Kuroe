using Kuroe.Kernel.Execution.Contract.PortContract;

namespace Kuroe.Kernel.Execution.Contract.Rule;

/// <summary>规则引用端口在当前执行中的状态：未产出、已产出且触发、已产出且不触发。
/// 未产出既不是触发也不是不触发，规则引用它时暂停判定。</summary>
public enum ExecutionRulePortState
{
    /// <summary>端口尚未产出。</summary>
    Missing,

    /// <summary>端口已产出且触发。</summary>
    Fired,

    /// <summary>端口已产出且不触发。</summary>
    Unfired,
}

/// <summary>规则引用端口及其当前状态，按表达式出现顺序去重。</summary>
/// <param name="Name">端口名。</param>
/// <param name="State">当前状态。</param>
public sealed record ExecutionRulePortEvaluation(
    ExecutionPortName Name,
    ExecutionRulePortState State);