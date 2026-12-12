using ErrorOr;
using Kuroe.Host.Ability.Tool.Contract.Shared.Arguments;
using Kuroe.Host.Ability.Tool.Contract.Shared.Results;
using Kuroe.Kernel.Execution.Shared.Contract;
using Kuroe.Kernel.Execution.Shared.Identity;
using Kuroe.Kernel.Execution.Shared.Ports;
using Kuroe.Kernel.Execution.Shared.Records;
using Kuroe.Kernel.Execution.Shared.Request;
using Kuroe.Kernel.Execution.Shared.Rules;
using Kuroe.Kernel.Execution.Shared.Runtime;
using Kuroe.Kernel.Execution.Shared.State;
using Xunit;

namespace Kuroe.Host.Ability.Tool.Implementation.ContractTools.Tests;

/// <summary>查看本轮契约状态的工具：报出步骤、轮次、状态、缺口与已上报的无法完成原因。</summary>
public sealed class StatusToolTests
{
    [Fact(DisplayName = "描述渲染回合契约")]
    public void Describe_renders_the_round_contract()
    {
        StatusTool tool = new(
            new FakeEntry(new ExecutionStatus(
                new ExecutionStepId("节点"), ExecutionState.Failed, [new ExecutionPortName("结论")],
                new CannotCompleteReport("缺少输入资料"))),
            2,
            5);

        ErrorOr<ToolPayload> result = tool.Function.Invoke(new ToolCallArguments(new Dictionary<string, object?>()));

        Assert.False(result.IsError);
        System.Text.Json.JsonElement data = result.Value.Data;
        Assert.Equal("节点", data.GetProperty("step").GetString());
        Assert.Equal(2, data.GetProperty("attempt").GetInt32());
        Assert.Equal(5, data.GetProperty("maxAttempts").GetInt32());
        Assert.Equal("缺少输入资料", data.GetProperty("cannotComplete").GetProperty("reason").GetString());
        Assert.Equal(["结论"], data.GetProperty("outstanding")
            .EnumerateArray().Select(item => item.GetString()));
        Assert.Equal("withdraw", data.GetProperty("nextAction").GetString());
    }

    [Fact(DisplayName = "状态工具给出已满足的规则状态")]
    public void Describe_renders_a_satisfied_rule()
    {
        StatusTool tool = new(
            new FakeEntry(new ExecutionStatus(
                new ExecutionStepId("节点"), ExecutionState.Running, [], null)
            {
                RuleEvaluations =
                [
                    Rule(
                        ExecutionRuleOutcome.Satisfied,
                        new ExecutionRulePortEvaluation(new ExecutionPortName("继续实施信号"), ExecutionRulePortState.Fired),
                        new ExecutionRulePortEvaluation(new ExecutionPortName("目标达成信号"), ExecutionRulePortState.Unfired)),
                ],
            }),
            1,
            5);

        string result = ToolResult.Render(tool.Function.Invoke(new ToolCallArguments(new Dictionary<string, object?>())));

        Assert.Contains("\"outcome\":\"Satisfied\"", result, StringComparison.Ordinal);
        Assert.Contains("\"继续实施信号\":\"Fired\"", result, StringComparison.Ordinal);
        Assert.Contains("\"目标达成信号\":\"Unfired\"", result, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "状态工具给出未满足的规则状态")]
    public void Describe_renders_a_violated_rule()
    {
        StatusTool tool = new(
            new FakeEntry(new ExecutionStatus(
                new ExecutionStepId("节点"), ExecutionState.Running, [], null)
            {
                RuleEvaluations =
                [
                    Rule(
                        ExecutionRuleOutcome.Violated,
                        new ExecutionRulePortEvaluation(new ExecutionPortName("继续实施信号"), ExecutionRulePortState.Fired),
                        new ExecutionRulePortEvaluation(new ExecutionPortName("目标达成信号"), ExecutionRulePortState.Fired)),
                ],
            }),
            1,
            5);

        string result = ToolResult.Render(tool.Function.Invoke(new ToolCallArguments(new Dictionary<string, object?>())));

        Assert.Contains("\"outcome\":\"Violated\"", result, StringComparison.Ordinal);
        Assert.Contains("\"expression\":{\"Count\"", result, StringComparison.Ordinal);
    }

    [Fact(DisplayName = "状态工具给出待判定的规则状态")]
    public void Describe_renders_a_pending_rule()
    {
        StatusTool tool = new(
            new FakeEntry(new ExecutionStatus(
                new ExecutionStepId("节点"), ExecutionState.Running, [], null)
            {
                RuleEvaluations =
                [
                    Rule(
                        ExecutionRuleOutcome.Pending,
                        new ExecutionRulePortEvaluation(new ExecutionPortName("继续实施信号"), ExecutionRulePortState.Fired),
                        new ExecutionRulePortEvaluation(new ExecutionPortName("目标达成信号"), ExecutionRulePortState.Missing)),
                ],
            }),
            1,
            5);

        string result = ToolResult.Render(tool.Function.Invoke(new ToolCallArguments(new Dictionary<string, object?>())));

        Assert.Contains("\"outcome\":\"Pending\"", result, StringComparison.Ordinal);
        Assert.Contains("\"目标达成信号\":\"Missing\"", result, StringComparison.Ordinal);
    }

    private static ExecutionRuleEvaluation Rule(
        ExecutionRuleOutcome outcome,
        params ExecutionRulePortEvaluation[] ports) =>
        new(
            new ExecutionRuleName("路由互斥"),
            outcome,
            "必须恰好触发一个",
            new ExecutionExpression.Count(
                [.. ports.Select(port => new ExecutionExpression.Port(port.Name))],
                ExecutionComparison.Exactly,
                1),
            ports);

    private sealed class FakeEntry(ExecutionStatus status) : IExecutionRequestEntry
    {
        public ExecutionId Id => new(1);

        ExecutionRequest IExecutionRequestEntry.Request => throw new NotSupportedException();

        public ExecutionStatus ReadStatus() => status;

        public ErrorOr<ExecutionStatus> SubmitOutputs(IReadOnlyList<ExecutionOutputValue> values) =>
            throw new NotSupportedException();

        public ErrorOr<ExecutionStatus> ReportCannotComplete(string reason) =>
            throw new NotSupportedException();

        public ErrorOr<ExecutionStatus> WithdrawCannotComplete() =>
            throw new NotSupportedException();

        public void AppendEntry(
            string label,
            string text,
            ProcessRecordLevel level = ProcessRecordLevel.Information)
        {
        }

        public void AppendRecord(
            string label,
            string text,
            ProcessRecordLevel level = ProcessRecordLevel.Information)
        {
        }

        public void AppendContent(string format, string label, string delta)
        {
        }

        public void ReportProgress(string text)
        {
        }
    }
}
