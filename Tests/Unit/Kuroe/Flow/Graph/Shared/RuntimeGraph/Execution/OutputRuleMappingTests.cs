using Kuroe.FlowDescription.Definition.Shared.Nodes;
using Kuroe.Flow.Graph.Shared.RuntimeGraph.Execution;
using Kuroe.Kernel.Execution.Shared.Rules;
using Kuroe.Kernel.Tasks.Shared;
using Xunit;

namespace Kuroe.Flow.Graph.Shared.Tests.RuntimeGraph.Execution;

/// <summary>定义层输出校验规则到执行规则表的映射：五类表达式、两种触发状态、三种比较词与提示文本逐项对应，
/// 未声明规则时为空。</summary>
public sealed class OutputRuleMappingTests
{
    private static readonly PortName Text = new("正文");
    private static readonly PortName Signal = new("结论");

    [Fact(DisplayName = "未声明规则时映射为空")]
    public void Undeclared_rules_map_to_null()
    {
        Assert.Null(OutputRuleMapping.ToExecutionRules(null));
        Assert.Null(OutputRuleMapping.ToExecutionRules(new OutputValidation([])));
    }

    [Fact(DisplayName = "规则名与提示文本原样映射")]
    public void Rule_name_and_message_are_kept()
    {
        ExecutionRuleTable table = Mapped(new OutputRule(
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
        ExecutionRuleTable table = Mapped(new OutputRule("成稿", new OutputExpression.Port(Text)));

        Assert.Null(Assert.Single(table.Rules).Message);
    }

    [Fact(DisplayName = "All 与 Any 的子表达式按原顺序映射")]
    public void Combinations_map_their_operands_in_order()
    {
        ExecutionRuleTable table = Mapped(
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
        ExecutionRuleTable table = Mapped(
            new OutputRule("否定", new OutputExpression.Not(new OutputExpression.Port(Signal))));

        ExecutionExpression.Not not = Assert.IsType<ExecutionExpression.Not>(Assert.Single(table.Rules).Expression);
        Assert.Equal(Signal.Value, PortOf(not.Operand));
    }

    [Fact(DisplayName = "两种触发状态各自映射")]
    public void Both_trigger_states_map()
    {
        ExecutionRuleTable table = Mapped(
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
        ExecutionRuleTable table = Mapped(
            new OutputRule(
                "比较",
                new OutputExpression.All([
                    Count(OutputComparison.AtLeast, 1),
                    Count(OutputComparison.AtMost, 1),
                    Count(OutputComparison.Exactly, 0),
                ])));

        ExecutionExpression.All all = Assert.IsType<ExecutionExpression.All>(Assert.Single(table.Rules).Expression);
        Assert.Equal(
            [ExecutionComparison.AtLeast, ExecutionComparison.AtMost, ExecutionComparison.Exactly],
            all.Operands.Select(operand => Assert.IsType<ExecutionExpression.Count>(operand).Comparison));
        Assert.Equal(
            [1, 1, 0],
            all.Operands.Select(operand => Assert.IsType<ExecutionExpression.Count>(operand).Value));
        Assert.All(
            all.Operands.Select(operand => Assert.IsType<ExecutionExpression.Count>(operand)),
            count => Assert.Equal([Text.Value, Signal.Value], count.Operands.Select(PortOf)));
    }

    [Fact(DisplayName = "多条规则按声明序映射")]
    public void Rules_keep_their_declared_order()
    {
        ExecutionRuleTable table = Mapped(
            new OutputRule("先", new OutputExpression.Port(Text)),
            new OutputRule("后", new OutputExpression.Port(Signal)));

        Assert.Equal(["先", "后"], table.Rules.Select(rule => rule.Name.Value));
    }

    private static OutputExpression.Count Count(OutputComparison comparison, int value) =>
        new([new OutputExpression.Port(Text), new OutputExpression.Port(Signal)], comparison, value);

    private static ExecutionRuleTable Mapped(params OutputRule[] rules) =>
        OutputRuleMapping.ToExecutionRules(new OutputValidation(rules))
            ?? throw new InvalidOperationException("规则表不应为空。");

    private static string PortOf(ExecutionExpression expression) =>
        Assert.IsType<ExecutionExpression.Port>(expression).Name.Value;
}