namespace Kuroe.Kernel.Execution.Contract.Rules;

/// <summary>规则在当前输出状态下的判定结果：成立、失败、等待端口产出。</summary>
public enum ExecutionRuleOutcome
{
    /// <summary>引用的端口全部已产出，表达式成立。</summary>
    Satisfied,

    /// <summary>引用的端口全部已产出，表达式不成立。</summary>
    Violated,

    /// <summary>引用的端口尚未全部产出，当前不能判定。</summary>
    Pending,
}