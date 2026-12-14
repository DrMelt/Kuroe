using ErrorOr;
using Kuroe.Kernel.Execution.Contract.ErrorModel;

namespace Kuroe.Kernel.Execution.Contract.Rule;

/// <summary>执行规则表：本次执行的全部规则。规则名在建立时校验为非空白且表内唯一，建立即满足不变量。
/// 规则只来自执行请求，不从别处推断。</summary>
public sealed record ExecutionRuleTable
{
    /// <summary>按规则项建立规则表，规则名空白或表内重复时抛出异常。</summary>
    /// <param name="rules">规则项，按声明序。</param>
    public ExecutionRuleTable(IReadOnlyList<ExecutionRule> rules)
    {
        if (Violation(rules) is { } message)
        {
            throw new ArgumentException(message, nameof(rules));
        }

        Rules = rules;
    }

    /// <summary>规则项，按声明序，规则名互不相同且非空白。</summary>
    public IReadOnlyList<ExecutionRule> Rules { get; }

    /// <summary>没有规则的表。</summary>
    public static ExecutionRuleTable Empty { get; } = new([]);

    /// <summary>按规则项建立规则表，规则名空白或表内重复时返回校验错误。</summary>
    public static ErrorOr<ExecutionRuleTable> Create(IReadOnlyList<ExecutionRule> rules) =>
        Violation(rules) is { } message
            ? [Error.Validation(ExecutionErrorCodes.Contract, message)]
            : new ExecutionRuleTable(rules);

    /// <summary>规则表不满足不变量时的说明：规则名空白或表内重复，满足时为空。</summary>
    private static string? Violation(IReadOnlyList<ExecutionRule> rules)
    {
        if (rules.FirstOrDefault(rule => string.IsNullOrWhiteSpace(rule.Name.Value)) is { } blank)
        {
            return $"执行规则名 {blank.Name} 不能为空。";
        }

        ExecutionRuleName? repeated = rules
            .GroupBy(rule => rule.Name)
            .Where(group => group.Count() > 1)
            .Select(group => (ExecutionRuleName?)group.Key)
            .FirstOrDefault();

        return repeated is { } duplicate ? $"执行规则名 {duplicate} 重复。" : null;
    }
}