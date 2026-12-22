using ErrorOr;
using Kuroe.Flow.Graph.Contract.RuntimeGraph.Node;
using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.Kernel.Input.Contract;
using Kuroe.Kernel.TaskModel.Contract;
using Kuroe.TestSupport;
using Xunit;
using Kuroe.Kernel.Execution.Contract;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Record;
using Kuroe.Kernel.Execution.Contract.Data;
using Kuroe.Kernel.Execution.Contract.Request;
using Kuroe.Kernel.Execution.Contract.Runtime;
using Kuroe.Kernel.Execution.Contract.Report;

namespace Kuroe.Host.Ability.Runner.Approval.Tests;

/// <summary>审批节点的执行运行器：登记等待批准，批准后交回空产出，取消时撤销登记。</summary>
public sealed class ApprovalExecutionRunnerTests
{
    private static readonly NodePath Path = NodePath.Of("整体", "审阅");
    private static readonly FlowStepPath Step = NodeStepPaths.From(Path);

    [Fact(DisplayName = "执行声明审批并返回空输出")]
    public async Task ExecutionDeclaresApprovalAndReturnsAnEmptyOutput()
    {
        StubInputChannel channel = new();
        ApprovalExecutionRunner runner = new(
            channel,
            new ApprovalExecutionParameters("确认计划", Step),
            new Entry(Request()), TestTime.Clock());

        Task<ErrorOr<ExecutionOutput>> running = runner.ExecuteAsync(CancellationToken.None);

        (FlowStepPath step, FlowPendingKind kind, string? question, InputReceiver receive) = Assert.Single(channel.Declared);
        Assert.Equal(Step, step);
        Assert.Equal(FlowPendingKind.Approve, kind);
        Assert.Equal("确认计划", question);

        receive(string.Empty);

        ErrorOr<ExecutionOutput> outcome = await running;
        Assert.False(outcome.IsError);
        Assert.Empty(outcome.Value.Values);
        Assert.Empty(channel.Declined);

        ApprovalExecutionReportPayload report = ApprovalReportCodec.Decode(runner.Data.Find(ApprovalExecutionReports.Format)!);
        Assert.Equal(ApprovalExecutionReports.Executor, runner.Executor);
        Assert.Equal(ExecutionReportPhase.Succeeded, report.Phase);
        Assert.True(report.Approved);
        Assert.Equal("确认计划", report.Question);
        Assert.Equal(0, report.OutputPorts);
        Assert.NotNull(report.Waited);
        Assert.Null(report.Detail);
    }

    [Fact(DisplayName = "审批按同名执行器端口产出停驻输入")]
    public async Task ApprovalProducesParkedInputsOnExecutorPorts()
    {
        StubInputChannel channel = new();
        ApprovalExecutionRunner runner = new(
            channel,
            new ApprovalExecutionParameters(null, Step),
            new Entry(Request(
                new ExecutionOutputPort(new ExecutionPortName("正文"), ExecutionPortKind.Text, false, false)
                {
                    Origin = ExecutionOutputOrigin.Executor,
                })),
            TestTime.Clock());

        Task<ErrorOr<ExecutionOutput>> running = runner.ExecuteAsync(CancellationToken.None);
        (FlowStepPath _, FlowPendingKind _, string? _, InputReceiver receive) = Assert.Single(channel.Declared);
        receive("批准");

        ErrorOr<ExecutionOutput> outcome = await running;

        Assert.False(outcome.IsError);
        ExecutionOutputValue text = Assert.Single(outcome.Value.Values);
        Assert.Equal("内容", text.Text);
        Assert.Single(text.Parts);
    }

    [Fact(DisplayName = "审批执行取消拒绝等待")]
    public async Task CancellationDeclinesTheWait()
    {
        StubInputChannel channel = new();
        ApprovalExecutionRunner runner = new(
            channel,
            new ApprovalExecutionParameters(null, Step),
            new Entry(Request()), TestTime.Clock());
        using CancellationTokenSource cancellation = new();

        Task<ErrorOr<ExecutionOutput>> running = runner.ExecuteAsync(cancellation.Token);
        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => running);
        Assert.Equal([Step], channel.Declined);

        ApprovalExecutionReportPayload report = ApprovalReportCodec.Decode(runner.Data.Find(ApprovalExecutionReports.Format)!);
        Assert.Equal(ExecutionReportPhase.Interrupted, report.Phase);
        Assert.False(report.Approved);
        Assert.NotNull(report.Detail);
    }

    private static ExecutionRequest Request(params ExecutionOutputPort[] outputs) =>
        new(
            new ExecutionOwnerId("task-1"),
            ExecutionStepPaths.From(Path),
            ApprovalExecutionReports.Executor,
            [new ExecutionInputPort(new ExecutionPortName("正文"), ExecutionPortKind.Text, true, null)],
            [new ExecutionInputValue(new ExecutionPortName("正文"), "内容", null)],
            outputs);

    private sealed class Entry(ExecutionRequest request) : IExecutionRequestEntry
    {
        public ExecutionId Id => new(1);

        ExecutionRequest IExecutionRequestEntry.Request => request;

        public ExecutionStatus ReadStatus() => throw new NotSupportedException();

        public ErrorOr<ExecutionStatus> SubmitOutputs(IReadOnlyList<ExecutionOutputValue> values) =>
            throw new NotSupportedException();

        public ErrorOr<ExecutionStatus> ReportCannotComplete(string reason) =>
            throw new NotSupportedException();

        public ErrorOr<ExecutionStatus> WithdrawCannotComplete() =>
            throw new NotSupportedException();

        public void AppendEntry(string label, string text, ProcessRecordLevel level = ProcessRecordLevel.Information)
        {
        }

        public void AppendRecord(string label, string text, ProcessRecordLevel level = ProcessRecordLevel.Information)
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
