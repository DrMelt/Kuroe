namespace Kuroe.Kernel.Execution.Contract.Rules;

/// <summary>执行规则求值的校验阶段。</summary>
public enum ExecutionValidationStage
{
    /// <summary>临时校验：只判定引用的端口全部已产出的规则，其余跳过。</summary>
    Provisional,

    /// <summary>最终校验：假定完整性已过，规则引用的端口仍缺时按输出不完整报错。</summary>
    Final,
}