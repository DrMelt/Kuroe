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

/// <summary>上报无法完成的工具：回执带上原因与本轮尚缺的端口。</summary>
public sealed class CannotCompleteToolTests
{
    [Fact(DisplayName = "报告渲染原因与剩余端口")]
    public void ReportRendersTheReasonAndTheRemainingPorts()
    {
        FakeEntry submitter = new()
        {
            Status = new ExecutionStatus(
                new ExecutionStepId("节点"), ExecutionState.Failed, [new ExecutionPortName("结论")],
                new CannotCompleteReport("缺少输入资料")),
        };
        CannotCompleteTool tool = new(submitter);

        ErrorOr<ToolPayload> result = tool.Function
            .Invoke(new ToolCallArguments(new Dictionary<string, object?> { ["reason"] = "缺少输入资料" }));

        Assert.False(result.IsError);
        Assert.Equal("缺少输入资料",
            result.Value.Data.GetProperty("cannotComplete").GetProperty("reason").GetString());
        Assert.Equal(["结论"], result.Value.Data.GetProperty("outstanding")
            .EnumerateArray().Select(item => item.GetString()));
        Assert.Equal("withdraw", result.Value.Data.GetProperty("nextAction").GetString());
    }

    [Fact(DisplayName = "报告错误返回给模型")]
    public void ReportErrorIsReturnedToTheModel()
    {
        FakeEntry submitter = new()
        {
            Failure = Error.Validation(ToolErrorCodes.Argument, "上报无法完成时必须给出原因。"),
        };
        CannotCompleteTool tool = new(submitter);

        ErrorOr<ToolPayload> result = tool.Function
            .Invoke(new ToolCallArguments(new Dictionary<string, object?>
            {
                ["reason"] = "缺少输入资料",
            }));

        result.AssertErrorCode(ToolErrorCodes.Argument);
        result.AssertErrorShownContains("上报无法完成时必须给出原因。");
    }

    private sealed class FakeEntry : IExecutionRequestEntry
    {
        public ExecutionId Id => new(1);

        ExecutionRequest IExecutionRequestEntry.Request => throw new NotSupportedException();

        public ExecutionStatus ReadStatus() => Status;

        public ErrorOr<ExecutionStatus> SubmitOutputs(IReadOnlyList<ExecutionOutputValue> values) =>
            throw new NotSupportedException();

        public ExecutionStatus Status { get; init; } =
            new(new ExecutionStepId("节点"), ExecutionState.Running, [], null);

        public Error? Failure { get; init; }

        public ErrorOr<ExecutionStatus> ReportCannotComplete(string reason) =>
            Failure is { } error ? error : Status;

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
