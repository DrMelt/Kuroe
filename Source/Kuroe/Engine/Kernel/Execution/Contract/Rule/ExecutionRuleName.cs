using ErrorOr;
using Kuroe.Kernel.Execution.Contract.ErrorModel;

namespace Kuroe.Kernel.Execution.Contract.Rule;

/// <summary>执行规则名。规则表内唯一由 <see cref="ExecutionRuleTable"/> 承担，经 <see cref="Create"/> 解析即非空白。展示即原文。</summary>
public readonly record struct ExecutionRuleName(string Value)
{
    /// <summary>解析规则名，拒绝空或全空白文本，解析成功即非空白。</summary>
    public static ErrorOr<ExecutionRuleName> Create(string name) =>
        string.IsNullOrWhiteSpace(name)
            ? [Error.Validation(ExecutionErrorCodes.Contract, "执行规则名不能为空。")]
            : new ExecutionRuleName(name.Trim());

    /// <summary>规则名的文本形式。</summary>
    public override string ToString() => Value;
}