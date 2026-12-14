using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Rule;

namespace Kuroe.Host.Ability.Tool.Implementation.ContractTool;

/// <summary>端口交回的触发条件摘要：按本次执行请求携带的规则表给出该端口触发位的最终要求。
/// 规则只取自执行请求，摘要只陈述规则对触发位的要求，不涉及端口产出方式与交回要求；
/// 要求无法表述成对该端口的一种陈述时不写摘要，装配不新增抛出路径。</summary>
internal static class ContractPortTriggers
{
    /// <summary>参数 schema 里触发条件摘要的键名，与端口取值的字段名区分。</summary>
    internal const string Field = "triggerRequirement";

    /// <summary>该端口触发位的最终要求，不承载触发、未声明规则或要求无法表述时为空。</summary>
    /// <param name="port">本次执行声明的输出端口。</param>
    /// <param name="rules">本次执行请求携带的规则表，未给出时为空。</param>
    internal static string? Summary(ExecutionOutputPort port, ExecutionRuleTable? rules)
    {
        if (!port.CarriesTrigger || rules is not { Rules.Count: > 0 } table)
        {
            return null;
        }

        if (!HoldsInvariant(table))
        {
            return null;
        }

        Requirement requirement = new();
        bool collected = table.Rules.All(rule => Collect(rule.Expression, port.Name, negated: false, requirement));

        return collected ? requirement.Text() : null;
    }

    /// <summary>规则表的不变量：规则名非空白且表内唯一。不满足时按无摘要处理，装配不抛出。</summary>
    /// <param name="table">本次执行请求携带的规则表。</param>
    private static bool HoldsInvariant(ExecutionRuleTable table) =>
        table.Rules.All(rule => !string.IsNullOrWhiteSpace(rule.Name.Value))
            && table.Rules.Select(rule => rule.Name).Distinct().Count() == table.Rules.Count;

    /// <summary>按一条规则表达式记下该端口的要求，表达式无法解释或要求无法成立时给出假。</summary>
    /// <param name="expression">当前表达式。</param>
    /// <param name="port">要给出要求的端口。</param>
    /// <param name="negated">当前表达式是否处在否定之下。</param>
    /// <param name="requirement">累计的要求。</param>
    private static bool Collect(
        ExecutionExpression expression,
        ExecutionPortName port,
        bool negated,
        Requirement requirement) =>
        expression switch
        {
            ExecutionExpression.Port literal => Take(literal, port, negated, requirement),
            ExecutionExpression.Negation not => Collect(not.Operand, port, !negated, requirement),
            ExecutionExpression.All all => Count(
                all.Operands, ExecutionComparison.AtLeast, all.Operands.Count, port, negated, requirement),
            ExecutionExpression.Any any => Count(
                any.Operands, ExecutionComparison.AtLeast, 1, port, negated, requirement),
            ExecutionExpression.Count count => Count(
                count.Operands, count.Comparison, count.Value, port, negated, requirement),
            _ => false,
        };

    /// <summary>端口取值的要求：未否定时要求该端口触发，否定时要求不触发。规则不涉及该端口时不记。</summary>
    private static bool Take(
        ExecutionExpression.Port literal,
        ExecutionPortName port,
        bool negated,
        Requirement requirement)
    {
        if (literal.Name == port)
        {
            requirement.RequireState(literal.State == ExecutionTriggerState.Fired != negated);
        }

        return true;
    }

    /// <summary>同组成立项数的要求：全部成立或全部不成立时逐项化为端口要求，其余记下该端口参与的计数要求。</summary>
    /// <param name="operands">参与计数的表达式。</param>
    /// <param name="comparison">计数的比较词。</param>
    /// <param name="value">计数的给定值。</param>
    /// <param name="port">要给出要求的端口。</param>
    /// <param name="negated">表达式是否处在否定之下。</param>
    /// <param name="requirement">累计的要求。</param>
    private static bool Count(
        IReadOnlyList<ExecutionExpression> operands,
        ExecutionComparison comparison,
        int value,
        ExecutionPortName port,
        bool negated,
        Requirement requirement)
    {
        if (Limit(operands.Count, comparison, value, negated) is not { } limit)
        {
            return false;
        }

        if (!operands.Any(operand => References(operand, port)))
        {
            return true;
        }

        return limit.Kind switch
        {
            CountKind.Free => true,
            CountKind.Every => operands.All(operand => Collect(operand, port, negated: false, requirement)),
            CountKind.None => operands.All(operand => Collect(operand, port, negated: true, requirement)),
            _ => requirement.RequireCount(limit.Kind, limit.Value),
        };
    }

    /// <summary>计数要求允许的成立项数落成一种陈述，给定值越出可统计范围时为空。</summary>
    /// <param name="total">参与计数的表达式个数。</param>
    /// <param name="comparison">计数的比较词。</param>
    /// <param name="value">计数的给定值。</param>
    /// <param name="negated">表达式是否处在否定之下。</param>
    private static CountLimit? Limit(int total, ExecutionComparison comparison, int value, bool negated) =>
        total == 0
            ? null
            : (comparison, negated) switch
            {
                (_, true) => Negated(total, comparison, value),
                (ExecutionComparison.AtLeast, false) => AtLeast(total, value),
                (ExecutionComparison.AtMost, false) => AtMost(total, value),
                (ExecutionComparison.Exactly, false) => Exactly(total, value),
                _ => null,
            };

    /// <summary>至少给定项数成立。</summary>
    private static CountLimit? AtLeast(int total, int value) => value switch
    {
        <= 0 => new CountLimit(CountKind.Free, value),
        _ when value > total => null,
        _ when value == total => new CountLimit(CountKind.Every, value),
        _ => new CountLimit(CountKind.AtLeast, value),
    };

    /// <summary>至多给定项数成立。</summary>
    private static CountLimit? AtMost(int total, int value) => value switch
    {
        _ when value >= total => new CountLimit(CountKind.Free, value),
        < 0 => null,
        0 => new CountLimit(CountKind.None, value),
        _ => new CountLimit(CountKind.AtMost, value),
    };

    /// <summary>恰好给定项数成立。</summary>
    private static CountLimit? Exactly(int total, int value) => value switch
    {
        < 0 => null,
        _ when value > total => null,
        _ when value == total => new CountLimit(CountKind.Every, value),
        0 => new CountLimit(CountKind.None, value),
        _ => new CountLimit(CountKind.Exactly, value),
    };

    /// <summary>取补后的计数要求：至少给定项数成立的反面是至多给定项数减一成立，恰好反之是不能恰好成立。</summary>
    private static CountLimit? Negated(int total, ExecutionComparison comparison, int value) => comparison switch
    {
        ExecutionComparison.AtLeast => AtMost(total, value - 1),
        ExecutionComparison.AtMost => AtLeast(total, value + 1),
        ExecutionComparison.Exactly when value >= 0 && value <= total => new CountLimit(CountKind.NotExactly, value),
        _ => null,
    };

    /// <summary>表达式是否引用了该端口。</summary>
    private static bool References(ExecutionExpression expression, ExecutionPortName port) =>
        expression switch
        {
            ExecutionExpression.Port literal => literal.Name == port,
            ExecutionExpression.Negation not => References(not.Operand, port),
            ExecutionExpression.All all => all.Operands.Any(operand => References(operand, port)),
            ExecutionExpression.Any any => any.Operands.Any(operand => References(operand, port)),
            ExecutionExpression.Count count => count.Operands.Any(operand => References(operand, port)),
            _ => false,
        };

    /// <summary>计数要求允许的成立项数形态。</summary>
    private enum CountKind
    {
        /// <summary>成立项数不受限制。</summary>
        Free,

        /// <summary>参与项全部成立。</summary>
        Every,

        /// <summary>参与项全部不成立。</summary>
        None,

        /// <summary>成立项数至少为给定值。</summary>
        AtLeast,

        /// <summary>成立项数至多为给定值。</summary>
        AtMost,

        /// <summary>成立项数恰好为给定值。</summary>
        Exactly,

        /// <summary>成立项数不能恰好为给定值。</summary>
        NotExactly,
    }

    /// <summary>计数要求的一种陈述形态与它对应的给定值。</summary>
    /// <param name="Kind">形态。</param>
    /// <param name="Value">给定值。</param>
    private sealed record CountLimit(CountKind Kind, int Value);

    /// <summary>一个端口在规则表下的要求：触发位要求与同组计数要求，按出现顺序去重。</summary>
    private sealed class Requirement
    {
        private readonly List<CountLimit> _counts = [];

        private bool _fires;

        private bool _stays;

        /// <summary>记下触发位要求。</summary>
        /// <param name="fires">要求触发时为真。</param>
        internal void RequireState(bool fires)
        {
            if (fires)
            {
                _fires = true;

                return;
            }

            _stays = true;
        }

        /// <summary>记下同组计数要求，重复的不再记。</summary>
        /// <param name="kind">计数要求的形态。</param>
        /// <param name="value">给定值。</param>
        internal bool RequireCount(CountKind kind, int value)
        {
            CountLimit limit = new(kind, value);
            if (!_counts.Contains(limit))
            {
                _counts.Add(limit);
            }

            return true;
        }

        /// <summary>摘要文本，没有要求或要求互相矛盾时为空。</summary>
        internal string? Text()
        {
            if (_fires && _stays)
            {
                return null;
            }

            List<string> parts = [];
            if (_fires)
            {
                parts.Add("要求触发");
            }

            if (_stays)
            {
                parts.Add("要求不触发");
            }

            parts.AddRange(_counts.Select(count => $"触发位参与同组计数，要求{Phrase(count)}"));

            return parts.Count == 0 ? null : string.Join('；', parts);
        }

        /// <summary>计数要求的措辞。</summary>
        private static string Phrase(CountLimit limit) => limit.Kind switch
        {
            CountKind.AtLeast => $"至少 {limit.Value} 项成立",
            CountKind.AtMost => $"至多 {limit.Value} 项成立",
            CountKind.NotExactly => $"不能恰好 {limit.Value} 项成立",
            _ => $"恰好 {limit.Value} 项成立",
        };
    }
}