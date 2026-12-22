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

namespace Kuroe.Host.Ability.Runner.Input.Tests;

/// <summary>输入节点的执行运行器：登记等待回答，回答作为执行内容交回，取消时撤销登记。</summary>
public sealed class InputExecutionRunnerTests
{
    private static readonly NodePath Path = NodePath.Of("整体", "收话");
    private static readonly FlowStepPath Step = NodeStepPaths.From(Path);

    [Fact(DisplayName = "执行声明接收并按执行器端口返回回答")]
    public async Task ExecutionDeclaresReceptionAndReturnsTheAnswer()
    {
        StubInputChannel channel = new();
        ExecutionPortName answer = new("回答");
        InputExecutionRunner runner = new(
            channel,
            new InputExecutionParameters("要做什么", Step),
            new Entry(Request(Port(answer))), TestTime.Clock());

        Task<ErrorOr<ExecutionOutput>> running = runner.ExecuteAsync(CancellationToken.None);

        (FlowStepPath step, FlowPendingKind kind, string? question, InputReceiver receive) = Assert.Single(channel.Declared);
        Assert.Equal(Step, step);
        Assert.Equal(FlowPendingKind.Input, kind);
        Assert.Equal("要做什么", question);

        receive("需要支持多语言");

        ErrorOr<ExecutionOutput> outcome = await running;
        Assert.False(outcome.IsError);
        ExecutionOutputValue value = Assert.Single(outcome.Value.Values);
        Assert.Equal(answer, value.Port);
        Assert.Equal("需要支持多语言", value.Text);
        Assert.Empty(channel.Declined);

        InputExecutionReportPayload report = InputReportCodec.Decode(runner.Data.Find(InputExecutionReports.Format)!);
        Assert.Equal(InputExecutionReports.Executor, runner.Executor);
        Assert.Equal(ExecutionReportPhase.Succeeded, report.Phase);
        Assert.True(report.Answered);
        Assert.Equal("需要支持多语言".Length, report.AnswerChars);
        Assert.Equal("要做什么", report.Question);
        Assert.Equal(Step.Value, report.Step);
        Assert.NotNull(report.Waited);
        Assert.Null(report.Detail);
    }

    [Fact(DisplayName = "取消交回可解码的中断报告")]
    public async Task ACancellationPublishesADecodableInterruptedReport()
    {
        StubInputChannel channel = new();
        InputExecutionRunner runner = new(
            channel,
            new InputExecutionParameters("要做什么", Step),
            new Entry(Request()), TestTime.Clock());
        using CancellationTokenSource cancellation = new();

        Task<ErrorOr<ExecutionOutput>> running = runner.ExecuteAsync(cancellation.Token);
        await cancellation.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => running);

        InputExecutionReportPayload report = InputReportCodec.Decode(runner.Data.Find(InputExecutionReports.Format)!);
        Assert.Equal(ExecutionReportPhase.Interrupted, report.Phase);
        Assert.False(report.Answered);
        Assert.Equal(0, report.AnswerChars);
        Assert.NotNull(report.Waited);
        Assert.NotNull(report.Detail);
    }

    [Fact(DisplayName = "空回答仍产出完整的执行器端口")]
    public async Task AnEmptyAnswerStillProducesEveryExecutorPort()
    {
        StubInputChannel channel = new();
        ExecutionPortName answer = new("回答");
        ExecutionPortName done = new("完成");
        InputExecutionRunner runner = new(
            channel,
            new InputExecutionParameters("要做什么", Step),
            new Entry(Request(Port(answer), Port(done, ExecutionPortKind.Signal))), TestTime.Clock());

        Task<ErrorOr<ExecutionOutput>> running = runner.ExecuteAsync(CancellationToken.None);
        (_, _, _, InputReceiver receive) = Assert.Single(channel.Declared);
        receive(string.Empty);

        ErrorOr<ExecutionOutput> outcome = await running;
        Assert.False(outcome.IsError);
        Assert.Equal(2, outcome.Value.Values.Count);
        Assert.Equal(string.Empty, outcome.Value.Values.Single(value => value.Port == answer).Text);
        Assert.Null(outcome.Value.Values.Single(value => value.Port == done).Text);
    }

    [Fact(DisplayName = "输入执行取消拒绝等待")]
    public async Task CancellationDeclinesTheWait()
    {
        StubInputChannel channel = new();
        InputExecutionRunner runner = new(
            channel,
            new InputExecutionParameters(null, Step),
            new Entry(Request()), TestTime.Clock());
        using CancellationTokenSource cancellation = new();

        Task<ErrorOr<ExecutionOutput>> running = runner.ExecuteAsync(cancellation.Token);
        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => running);
        Assert.Equal([Step], channel.Declined);
    }

    private static ExecutionRequest Request(params ExecutionOutputPort[] ports) =>
        new(
            new ExecutionOwnerId("task-1"),
            ExecutionStepPaths.From(Path),
            InputExecutionReports.Executor,
            [],
            [],
            ports);

    /// <summary>执行器输出端口，默认承载文本。</summary>
    private static ExecutionOutputPort Port(ExecutionPortName name, ExecutionPortKind kind = ExecutionPortKind.Text) =>
        new(name, kind, true, false)
        {
            Origin = ExecutionOutputOrigin.Executor,
        };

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
