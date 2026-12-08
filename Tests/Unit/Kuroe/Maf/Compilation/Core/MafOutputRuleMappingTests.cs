using ErrorOr;
using Kuroe.FlowDescription.Definition.Shared.Nodes;
using Kuroe.Kernel.Execution.Shared.Rules;
using Kuroe.Kernel.Tasks.Shared;
using Kuroe.Maf.Compilation.Projection;
using Xunit;

namespace Kuroe.Maf.Compilation.Tests;

/// <summary>定义层输出校验规则到执行规则表的 MAF 映射：五类表达式、两种触发状态、三种比较词与提示文本逐项对应，
/// 未声明规则时为空，规则表不满足不变量时给出流程诊断而不抛出。</summary>
public sealed class MafOutputRuleMappingTests
{
    private static readonly PortName Text = new("正文");
    private static readonly PortName Signal = new("结论");

    [Fact(DisplayName = "未声明规则时映射为空")]
    public void Undeclared_rules_map_to_null()
    {
        Assert.Null(Mapped((OutputValidation?)null).Value);
        Assert.Null(Mapped(new OutputValidation([])).Value);
    }

    [Fact(DisplayName = "规则名与提示文本原样映射")]
    public void Rule_name_and_message_are_kept()
    {
        ExecutionRuleTable table = Table(new OutputRule(
            "成稿",
            new OutputExpression.Port(Text),
            "正文必须交回"));

        ExecutionRule rule = Assert.Single(table.Rules);
        Assert.Equal("成稿", rule.Name.Value);
        Assert.Equal("正文必须交回", rule.Message);
    }

    [Fact(DisplayName = "提示文本缺省时保持缺省")]
    public void An_absent_message_stays_absent()
    {
        ExecutionRuleTable table = Table(new OutputRule("成稿", new OutputExpression.Port(Text)));

        Assert.Null(Assert.Single(table.Rules).Message);
    }

    [Fact(DisplayName = "All 与 Any 的子表达式按原顺序映射")]
    public void Combinations_map_their_operands_in_order()
    {
        ExecutionRuleTable table = Table(
            new OutputRule(
                "组合",
                new OutputExpression.All([
                    new OutputExpression.Any([
                        new OutputExpression.Port(Text),
                        new OutputExpression.Port(Signal),
                    ]),
                    new OutputExpression.Port(Text),
                ])));

        ExecutionExpression.All all = Assert.IsType<ExecutionExpression.All>(Assert.Single(table.Rules).Expression);
        Assert.Equal(2, all.Operands.Count);
        ExecutionExpression.Any any = Assert.IsType<ExecutionExpression.Any>(all.Operands[0]);
        Assert.Equal([Text.Value, Signal.Value], any.Operands.Select(PortOf));
        Assert.Equal(Text.Value, PortOf(all.Operands[1]));
    }

    [Fact(DisplayName = "Not 的运算元映射")]
    public void Not_maps_its_operand()
    {
        ExecutionRuleTable table = Table(
            new OutputRule("否定", new OutputExpression.Not(new OutputExpression.Port(Signal))));

        ExecutionExpression.Not not = Assert.IsType<ExecutionExpression.Not>(Assert.Single(table.Rules).Expression);
        Assert.Equal(Signal.Value, PortOf(not.Operand));
    }

    [Fact(DisplayName = "两种触发状态各自映射")]
    public void Both_trigger_states_map()
    {
        ExecutionRuleTable table = Table(
            new OutputRule(
                "状态",
                new OutputExpression.All([
                    new OutputExpression.Port(Text, TriggerState.Fired),
                    new OutputExpression.Port(Signal, TriggerState.Unfired),
                ])));

        ExecutionExpression.All all = Assert.IsType<ExecutionExpression.All>(Assert.Single(table.Rules).Expression);
        Assert.Equal(
            [ExecutionTriggerState.Fired, ExecutionTriggerState.Unfired],
            all.Operands.Select(operand => Assert.IsType<ExecutionExpression.Port>(operand).State));
    }

    [Fact(DisplayName = "三种比较词与给定值映射")]
    public void All_comparisons_map_with_their_value()
    {
        ExecutionRuleTable table = Table(
            new OutputRule(
                "比较",
                new OutputExpression.All([
                    Count(OutputComparison.AtLeast, 1),
                    Count(OutputComparison.AtMost, 1),
                    Count(OutputComparison.Exactly, 0),
                ])));

        ExecutionExpression.All all = Assert.IsType<ExecutionExpression.All>(Assert.Single(table.Rules).Expression);
        ExecutionExpression.Count[] counts =
            [.. all.Operands.Select(operand => Assert.IsType<ExecutionExpression.Count>(operand))];
        Assert.Equal(
            [ExecutionComparison.AtLeast, ExecutionComparison.AtMost, ExecutionComparison.Exactly],
            counts.Select(count => count.Comparison));
        Assert.Equal([1, 1, 0], counts.Select(count => count.Value));
        Assert.All(counts, count => Assert.Equal([Text.Value, Signal.Value], count.Operands.Select(PortOf)));
    }

    [Fact(DisplayName = "多条规则按声明序映射")]
    public void Rules_keep_their_declared_order()
    {
        ExecutionRuleTable table = Table(
            new OutputRule("先", new OutputExpression.Port(Text)),
            new OutputRule("后", new OutputExpression.Port(Signal)));

        Assert.Equal(["先", "后"], table.Rules.Select(rule => rule.Name.Value));
    }

    [Fact(DisplayName = "规则名重复时给出流程诊断而不抛出")]
    public void A_duplicated_rule_name_becomes_a_flow_diagnostic()
    {
        ErrorOr<ExecutionRuleTable?> mapped = Mapped(
            new OutputRule("成稿", new OutputExpression.Port(Text)),
            new OutputRule("成稿", new OutputExpression.Port(Signal)));

        Assert.True(mapped.IsError);
        Error error = mapped.FirstError;
        Assert.Equal(FlowErrorCodes.FlowComposition, error.Code);
        Assert.Contains("执行规则名 成稿 重复", error.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "规则名为空白时给出流程诊断而不抛出")]
    public void A_blank_rule_name_becomes_a_flow_diagnostic()
    {
        ErrorOr<ExecutionRuleTable?> mapped = Mapped(new OutputRule(" ", new OutputExpression.Port(Text)));

        Assert.True(mapped.IsError);
        Assert.Equal(FlowErrorCodes.FlowComposition, mapped.FirstError.Code);
    }

    private static OutputExpression.Count Count(OutputComparison comparison, int value) =>
        new([new OutputExpression.Port(Text), new OutputExpression.Port(Signal)], comparison, value);

    private static ExecutionRuleTable Table(params OutputRule[] rules) =>
        Mapped(new OutputValidation(rules)).Value
            ?? throw new InvalidOperationException("规则表不应为空。");

    private static ErrorOr<ExecutionRuleTable?> Mapped(OutputValidation? validation) =>
        MafOutputRuleMapping.ToExecutionRules(validation, "规则");

    private static ErrorOr<ExecutionRuleTable?> Mapped(params OutputRule[] rules) =>
        Mapped(new OutputValidation(rules));

    private static string PortOf(ExecutionExpression expression) =>
        Assert.IsType<ExecutionExpression.Port>(expression).Name.Value;
}