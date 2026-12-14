namespace Kuroe.Kernel.Execution.Contract.Rules;

/// <summary>一条执行规则：规则名用于诊断，表达式给出必须成立的条件，提示文本在规则不成立时使用。
/// 表达式承担 <c>Assert</c>；需要前置条件 <c>When</c> 时写成 <c>Any[Not(When), Assert]</c>，省略即恒成立。</summary>
/// <param name="Name">规则名，规则表内唯一且非空白。</param>
/// <param name="Expression">规则必须成立的条件。</param>
/// <param name="Message">规则不成立时的提示文本，未给出时由求值方措辞。</param>
public sealed record ExecutionRule(
    ExecutionRuleName Name,
    ExecutionExpression Expression,
    string? Message = null);