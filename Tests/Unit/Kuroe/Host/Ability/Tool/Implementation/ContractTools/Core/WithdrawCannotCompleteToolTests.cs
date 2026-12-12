using ErrorOr;
using Kuroe.Host.Ability.Tool.Contract.Shared.Arguments;
using Kuroe.Host.Ability.Tool.Contract.Shared.Results;
using Kuroe.Kernel.Execution.Shared.Contract;
using Kuroe.Kernel.Execution.Shared.Identity;
using Kuroe.Kernel.Execution.Shared.Ports;
using Kuroe.Kernel.Execution.Shared.Records;
using Kuroe.Kernel.Execution.Shared.Request;
using Kuroe.Kernel.Execution.Shared.Runtime;
using Kuroe.Kernel.Execution.Shared.State;
using Xunit;

namespace Kuroe.Host.Ability.Tool.Implementation.ContractTools.Tests;

/// <summary>撤回无法完成的工具：回执带上撤回后的契约状态，错误原样交回模型。</summary>
public sealed class WithdrawCannotCompleteToolTests
{
    [Fact(DisplayName = "撤回渲染后的剩余端口")]
    public void Withdraw_renders_the_remaining_ports()
    {
        FakeEntry entry = new()
        {
            Status = new ExecutionStatus(
                new ExecutionStepId("节点"), ExecutionState.Running, [new ExecutionPortName("结论")], null),
        };
        WithdrawCannotCompleteTool tool = new(entry);

        ErrorOr<ToolPayload> result = tool.Function
            .Invoke(new ToolCallArguments(new Dictionary<string, object?>()));

        Assert.False(result.IsError);
        Assert.Equal(System.Text.Json.JsonValueKind.Null,
            result.Value.Data.GetProperty("cannotComplete").ValueKind);
        Assert.Equal(["结论"], result.Value.Data.GetProperty("outstanding")
            .EnumerateArray().Select(item => item.GetString()));
        Assert.Equal("submit", result.Value.Data.GetProperty("nextAction").GetString());
    }

    [Fact(DisplayName = "撤回错误返回给模型")]
    public void Withdraw_error_is_returned_to_the_model()
    {
        FakeEntry entry = new()
        {
            Failure = Error.Validation("CannotComplete.Reason", "本轮没有上报无法完成。"),
        };
        WithdrawCannotCompleteTool tool = new(entry);

        ErrorOr<ToolPayload> result = tool.Function
            .Invoke(new ToolCallArguments(new Dictionary<string, object?>()));

        Assert.True(result.IsError);
        Assert.Equal("本轮没有上报无法完成。", result.FirstError.Description);
    }

    private sealed class FakeEntry : IExecutionRequestEntry
    {
        public ExecutionId Id => new(1);

        ExecutionRequest IExecutionRequestEntry.Request => throw new NotSupportedException();

        public ExecutionStatus ReadStatus() => Status;

        public ExecutionStatus Status { get; init; } =
            new(new ExecutionStepId("节点"), ExecutionState.Running, [], null);

        public Error? Failure { get; init; }

        public ErrorOr<ExecutionStatus> SubmitOutputs(IReadOnlyList<ExecutionOutputValue> values) =>
            throw new NotSupportedException();

        public ErrorOr<ExecutionStatus> ReportCannotComplete(string reason) =>
            throw new NotSupportedException();

        public ErrorOr<ExecutionStatus> WithdrawCannotComplete() =>
            Failure is { } error ? error : Status;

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
