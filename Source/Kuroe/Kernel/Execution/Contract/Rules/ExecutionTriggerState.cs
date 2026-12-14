namespace Kuroe.Kernel.Execution.Contract.Rules;

/// <summary>执行规则里输出端口本轮触发状态的取值：产出的端口是否驱动下游。未写状态时按触发。</summary>
public enum ExecutionTriggerState
{
    /// <summary>本轮产出触发下游。</summary>
    Fired,

    /// <summary>本轮产出只刷新内容，不触发下游。</summary>
    Unfired,
}