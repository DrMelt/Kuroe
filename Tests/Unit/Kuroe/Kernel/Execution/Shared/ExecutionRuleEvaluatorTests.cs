using ErrorOr;
using Kuroe.Kernel.Execution.Shared.Contract;
using Kuroe.Kernel.Execution.Shared.Errors;
using Kuroe.Kernel.Execution.Shared.Identity;
using Kuroe.Kernel.Execution.Shared.Output;
using Kuroe.Kernel.Execution.Shared.Ports;
using Kuroe.Kernel.Execution.Shared.Request;
using Kuroe.Kernel.Execution.Shared.Rules;
using Xunit;

namespace Kuroe.Kernel.Execution.Shared.Tests;

/// <summary>执行规则求值：按统一已产出视图判定，未产出端口不是不触发，临时校验跳过未齐备的规则。</summary>
public sealed class ExecutionRuleEvaluatorTests
{
    private static readonly ExecutionPortName Text = new("正文");
    private static readonly ExecutionPortName Signal = new("结论");
    private static readonly ExecutionPortName Other = new("补充");

    [Fact(DisplayName = "没有规则表时直接通过")]
    public void No_rules_pass() =>
        Assert.False(Evaluate([], ExecutionOutputState.Empty).IsError);

    [Fact(DisplayName = "执行请求未带规则表时直接通过")]
    public void A_request_without_rules_passes()
    {
        ExecutionRequest request = new(
            new ExecutionOwnerId("task"),
            new ExecutionStepId("step"),
            new ExecutorIdentity("test.executor"),
            [],
            [],
            []);

        Assert.Null(request.Rules);
        Assert.False(ExecutionRuleEvaluator.Evaluate(
            request,
            ExecutionOutputState.Empty.Outputs,
            ExecutionValidationStage.Final).IsError);
    }

    [Fact(DisplayName = "要求触发在已产出且触发时成立")]
    public void A_fired_port_satisfies_a_fired_requirement() =>
        Assert.False(Evaluate([Port(Text)], Produced(Fired(Text))).IsError);

    [Fact(DisplayName = "要求触发在已产出且不触发时不成立")]
    public void An_unfired_port_breaks_a_fired_requirement()
    {
        ErrorOr<Success> evaluated = Evaluate([Port(Text)], Produced(Unfired(Text)));

        Assert.True(evaluated.IsError);
        Assert.Equal(ExecutionErrorCodes.RuleFailed, evaluated.FirstError.Code);
    }

    [Fact(DisplayName = "要求不触发在已产出且不触发时成立")]
    public void An_unfired_port_satisfies_an_unfired_requirement() =>
        Assert.False(Evaluate([Port(Text, ExecutionTriggerState.Unfired)], Produced(Unfired(Text))).IsError);

    [Fact(DisplayName = "要求不触发在已产出且触发时不成立")]
    public void A_fired_port_breaks_an_unfired_requirement()
    {
        ErrorOr<Success> evaluated = Evaluate([Port(Text, ExecutionTriggerState.Unfired)], Produced(Fired(Text)));

        Assert.True(evaluated.IsError);
        Assert.Equal(ExecutionErrorCodes.RuleFailed, evaluated.FirstError.Code);
    }

    [Fact(DisplayName = "未产出端口不被当作不触发")]
    public void A_missing_port_is_not_an_unfired_port()
    {
        ErrorOr<Success> evaluated = Evaluate(
            [Port(Text, ExecutionTriggerState.Unfired)],
            ExecutionOutputState.Empty,
            ExecutionValidationStage.Final);

        Assert.True(evaluated.IsError);
        Assert.Equal(ExecutionErrorCodes.OutputIncomplete, evaluated.FirstError.Code);
    }

    [Fact(DisplayName = "临时校验跳过引用端口尚未齐全的规则")]
    public void Provisional_validation_skips_rules_with_missing_ports()
    {
        ExecutionOutputState outputs = Produced(Unfired(Text));

        ErrorOr<Success> evaluated = Evaluate(
            [new ExecutionExpression.All([Port(Text), Port(Signal)])],
            outputs);

        Assert.False(evaluated.IsError);
    }

    [Fact(DisplayName = "临时校验不把未产出端口记为不触发成立")]
    public void Provisional_validation_never_counts_a_missing_port_as_an_unfired_one()
    {
        ExecutionExpression rule = new ExecutionExpression.All(
            [Port(Signal, ExecutionTriggerState.Unfired), Port(Text, ExecutionTriggerState.Unfired)]);

        Assert.False(Evaluate([rule], Produced(Fired(Text))).IsError);
    }

    [Fact(DisplayName = "临时校验仍判定端口齐全的规则")]
    public void Provisional_validation_still_judges_complete_rules()
    {
        ErrorOr<Success> evaluated = Evaluate([Port(Text)], Produced(Unfired(Text)));

        Assert.Equal(ExecutionErrorCodes.RuleFailed, evaluated.FirstError.Code);
        Assert.Contains("正文=已产出且不触发", evaluated.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "最终校验在端口仍缺时返回输出不完整")]
    public void Final_validation_reports_incomplete_output_for_missing_ports()
    {
        ErrorOr<Success> evaluated = Evaluate(
            [new ExecutionExpression.All([Port(Text), Port(Signal)])],
            ExecutionOutputState.Empty,
            ExecutionValidationStage.Final);

        Assert.True(evaluated.IsError);
        Assert.Equal(ExecutionErrorCodes.OutputIncomplete, evaluated.FirstError.Code);
        Assert.Contains(Text.Value, evaluated.FirstError.Description, StringComparison.Ordinal);
        Assert.Contains(Signal.Value, evaluated.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "最终校验判定端口齐全的规则")]
    public void Final_validation_judges_a_complete_rule()
    {
        ErrorOr<Success> evaluated = Evaluate(
            [Port(Text)],
            Produced(Unfired(Text)),
            ExecutionValidationStage.Final);

        Assert.True(evaluated.IsError);
        Assert.Equal(ExecutionErrorCodes.RuleFailed, evaluated.FirstError.Code);
    }

    [Fact(DisplayName = "规则失败与输出不完整使用不同错误码")]
    public void Rule_failure_and_incomplete_output_use_different_codes()
    {
        ErrorOr<Success> failed = Evaluate([Port(Text)], Produced(Unfired(Text)));
        ErrorOr<Success> incomplete = Evaluate(
            [Port(Text)],
            ExecutionOutputState.Empty,
            ExecutionValidationStage.Final);

        Assert.NotEqual(failed.FirstError.Code, incomplete.FirstError.Code);
        Assert.Equal(ExecutionErrorCodes.RuleFailed, failed.FirstError.Code);
        Assert.Equal(ExecutionErrorCodes.OutputIncomplete, incomplete.FirstError.Code);
    }

    [Fact(DisplayName = "省略 When 时规则恒需成立")]
    public void Omitting_the_condition_always_requires_the_assertion()
    {
        Assert.True(Evaluate([Port(Signal)], Produced(Unfired(Signal))).IsError);
        Assert.False(Evaluate([Port(Signal)], Produced(Fired(Signal))).IsError);
    }

    [Fact(DisplayName = "When 取反后前置条件成立时才要求断言")]
    public void A_negated_condition_gates_the_assertion()
    {
        ExecutionExpression when = Port(Text);
        ExecutionExpression assert = Port(Signal);
        ExecutionExpression rule = new ExecutionExpression.Any([new ExecutionExpression.Not(when), assert]);

        Assert.False(Evaluate([rule], Produced(Unfired(Text), Fired(Signal))).IsError);
        Assert.False(Evaluate([rule], Produced(Unfired(Text), Unfired(Signal))).IsError);
        Assert.False(Evaluate([rule], Produced(Fired(Text))).IsError);
        Assert.True(Evaluate([rule], Produced(Fired(Text), Unfired(Signal))).IsError);
    }

    [Fact(DisplayName = "Count 三种比较词都按给定值判定")]
    public void Count_compares_with_each_comparison()
    {
        ExecutionOutputState outputs = Produced(Fired(Text), Unfired(Signal), Unfired(Other));

        Assert.False(Evaluate([Count(ExecutionComparison.AtLeast, 1)], outputs).IsError);
        Assert.True(Evaluate([Count(ExecutionComparison.AtLeast, 2)], outputs).IsError);
        Assert.False(Evaluate([Count(ExecutionComparison.AtMost, 1)], outputs).IsError);
        Assert.True(Evaluate([Count(ExecutionComparison.AtMost, 0)], outputs).IsError);
        Assert.False(Evaluate([Count(ExecutionComparison.Exactly, 1)], outputs).IsError);
        Assert.True(Evaluate([Count(ExecutionComparison.Exactly, 2)], outputs).IsError);
    }

    [Fact(DisplayName = "无法完成上报不改变求值结果")]
    public void A_cannot_complete_report_does_not_change_evaluation()
    {
        ExecutionOutputState outputs = new(
            ExecutionOutputCache.Empty.WriteTo(ExecutionOutputOrigin.Contract, [Unfired(Text)]),
            new CannotCompleteReport("缺少资料"));

        ErrorOr<Success> evaluated = Evaluate([Port(Text)], outputs);

        Assert.True(evaluated.IsError);
        Assert.Equal(ExecutionErrorCodes.RuleFailed, evaluated.FirstError.Code);
    }

    [Fact(DisplayName = "求值只看统一视图不区分端口来源段")]
    public void Evaluation_reads_the_merged_view_only()
    {
        ExecutionOutputState outputs = new(
            ExecutionOutputCache.Empty.WriteTo(ExecutionOutputOrigin.Executor, [Fired(Text)]));

        Assert.False(Evaluate([Port(Text)], outputs).IsError);
    }

    [Fact(DisplayName = "规则失败带出规则名与提示文本")]
    public void A_rule_failure_carries_the_name_and_message()
    {
        ErrorOr<Success> evaluated = EvaluateRules(
            [new ExecutionRule(new ExecutionRuleName("成稿"), Port(Text), "正文未成稿")],
            Produced(Unfired(Text)));

        Assert.Contains("成稿", evaluated.FirstError.Description, StringComparison.Ordinal);
        Assert.Contains("正文未成稿", evaluated.FirstError.Description, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "规则状态区分已满足、未满足与待判定")]
    public void Inspect_reports_rule_outcomes_and_port_states()
    {
        ExecutionPortName first = new("第一");
        ExecutionPortName second = new("第二");
        ExecutionRule satisfied = new(new ExecutionRuleName("已满足"), Port(first));
        ExecutionRule violated = new(
            new ExecutionRuleName("未满足"),
            Port(first, ExecutionTriggerState.Unfired));
        ExecutionRule pending = new(
            new ExecutionRuleName("待判定"),
            new ExecutionExpression.All([Port(first), Port(second)]));
        ExecutionOutputState outputs = Produced(Fired(first));

        IReadOnlyList<ExecutionRuleEvaluation> evaluated = ExecutionRuleEvaluator.Inspect(
            Request([satisfied, violated, pending]),
            outputs.Outputs);

        Assert.Collection(
            evaluated,
            item =>
            {
                Assert.Equal(ExecutionRuleOutcome.Satisfied, item.Outcome);
                Assert.Equal(ExecutionRulePortState.Fired, Assert.Single(item.Ports).State);
            },
            item =>
            {
                Assert.Equal(ExecutionRuleOutcome.Violated, item.Outcome);
                Assert.Equal(ExecutionRulePortState.Fired, Assert.Single(item.Ports).State);
            },
            item =>
            {
                Assert.Equal(ExecutionRuleOutcome.Pending, item.Outcome);
                Assert.Equal([first, second], item.Ports.Select(port => port.Name));
                Assert.Equal([second], item.MissingPorts);
            });
    }

    private static ErrorOr<Success> Evaluate(
        IReadOnlyList<ExecutionExpression> expressions,
        ExecutionOutputState state,
        ExecutionValidationStage stage = ExecutionValidationStage.Provisional) =>
        EvaluateRules(
            [.. expressions.Select((expression, index) =>
                new ExecutionRule(new ExecutionRuleName($"规则{index}"), expression))],
            state,
            stage);

    private static ExecutionExpression.Port Port(
        ExecutionPortName name,
        ExecutionTriggerState state = ExecutionTriggerState.Fired) =>
        new(name, state);

    private static ExecutionExpression.Count Count(ExecutionComparison comparison, int value) =>
        new([Port(Text), Port(Signal), Port(Other)], comparison, value);

    private static ErrorOr<Success> EvaluateRules(
        IReadOnlyList<ExecutionRule> rules,
        ExecutionOutputState state,
        ExecutionValidationStage stage = ExecutionValidationStage.Provisional) =>
        ExecutionRuleEvaluator.Evaluate(Request(rules), state.Outputs, stage);

    private static ExecutionRequest Request(IReadOnlyList<ExecutionRule> rules) =>
        new(
            new ExecutionOwnerId("task"),
            new ExecutionStepId("step"),
            new ExecutorIdentity("test.executor"),
            [],
            [],
            [])
        {
            Rules = new ExecutionRuleTable(rules),
        };

    private static ExecutionOutputValue Fired(ExecutionPortName port) => new(port, null);

    private static ExecutionOutputValue Unfired(ExecutionPortName port) => new(port, null, false);

    private static ExecutionOutputState Produced(params ExecutionOutputValue[] values) =>
        new(ExecutionOutputCache.Empty.WriteTo(ExecutionOutputOrigin.Contract, values));
}