using ErrorOr;
using Kuroe.Host.Ability.Tool.Surface.Contract.Argument;
using Kuroe.Host.Ability.Tool.Surface.Contract.ErrorModel;
using Kuroe.Host.Ability.Tool.Surface.Contract.Result;
using Kuroe.Kernel.Execution.Contract;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Record;
using Kuroe.Kernel.Execution.Contract.Request;
using Kuroe.Kernel.Execution.Contract.Runtime;
using Kuroe.Kernel.Execution.Contract.State;
using Kuroe.TestSupport;
using Xunit;

namespace Kuroe.Host.Ability.Tool.Implementation.ContractTool.Tests;

/// <summary>撤回无法完成的工具：回执带上撤回后的契约状态，错误原样交回模型。</summary>
public sealed class WithdrawCannotCompleteToolTests
{
    [Fact(DisplayName = "撤回渲染后的剩余端口")]
    public void WithdrawRendersTheRemainingPorts()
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
    public void WithdrawErrorIsReturnedToTheModel()
    {
        FakeEntry entry = new()
        {
            Failure = Error.Validation(ToolErrorCodes.Argument, "本轮没有上报无法完成。"),
        };
        WithdrawCannotCompleteTool tool = new(entry);

        ErrorOr<ToolPayload> result = tool.Function
            .Invoke(new ToolCallArguments(new Dictionary<string, object?>()));

        result.AssertErrorCode(ToolErrorCodes.Argument);
        result.AssertErrorShownContains("本轮没有上报无法完成。");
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
