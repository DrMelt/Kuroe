namespace Kuroe.Kernel.Execution.Contract.Rules;

/// <summary>执行规则里统计个数的比较词表：统计出的个数与给定值比较。</summary>
public enum ExecutionComparison
{
    /// <summary>不少于给定值。</summary>
    AtLeast,

    /// <summary>不多于给定值。</summary>
    AtMost,

    /// <summary>恰好等于给定值。</summary>
    Exactly,
}