using ErrorOr;
using Kuroe.TestSupport;
using Xunit;
using NeutralExecution = Kuroe.Kernel.Execution.ExecutionInstance;
using Kuroe.Kernel.Execution.Contract;
using Kuroe.Kernel.Execution.Contract.ErrorModel;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.Record;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Request;
using Kuroe.Kernel.Execution.Contract.Restore;
using Kuroe.Kernel.Execution.Contract.Runtime;
using Kuroe.Kernel.Execution.Contract.State;
using Kuroe.Kernel.Execution.Contract.Data;

namespace Kuroe.Kernel.Execution.Tests;

/// <summary>执行包裹：建立运行器、附加过程记录与用量来源、收口与异常映射。</summary>
public sealed class ExecutionRunTests
{
    [Fact(DisplayName = "运行附加运行器来源并收口成功")]
    public async Task RunAttachesRunnerSourcesAndSettlesSuccess()
    {
        TestRunner runner = new()
        {
            DataValue = new ExecutionData(
                new ExecutionPayload("test.data.v1", """{"requests":1}"""),
                new ExecutionPayload("test", "data"),
                new ExecutionPayload("test.report.v1", "{\"phase\":\"succeeded\"}")),
        };
        runner.OnExecute = _ =>
        {
            runner.Log.AppendEntry("测试", "运行");

            return Task.FromResult<ErrorOr<ExecutionOutput>>(ExecutionOutput.FromPorts([]));
        };
        NeutralExecution execution = new(new ExecutionId(1), Request(), TestTime.Clock());
        execution.AttachRecordWriter(runner.Log);

        ExecutionRun run = ExecutionRun.Create(execution, Invocation(runner));
        await run.ExecuteAsync();

        ExecutionSnapshot snapshot = execution.Snapshot();
        Assert.Equal(ExecutionState.Succeeded, snapshot.State);
        Assert.Equal("运行", Assert.Single(runner.Log.Entries).Text);
        Assert.Equal(runner.DataValue, snapshot.Data);
    }

    [Fact(DisplayName = "运行把运行器错误记录为失败")]
    public async Task RunRecordsARunnerErrorAsFailure()
    {
        TestRunner runner = new()
        {
            DataValue = new ExecutionData(Report: new ExecutionPayload("test.report.v1", "{\"phase\":\"failed\"}")),
            OnExecute = _ => Task.FromResult<ErrorOr<ExecutionOutput>>(
                Error.Failure("Test.Failure", "失败。")),
        };
        NeutralExecution execution = new(new ExecutionId(1), Request(), TestTime.Clock());
        execution.AttachRecordWriter(runner.Log);

        ExecutionRun run = ExecutionRun.Create(execution, Invocation(runner));
        await run.ExecuteAsync();

        ExecutionSnapshot snapshot = execution.Snapshot();
        Assert.Equal(ExecutionState.Failed, snapshot.State);
        Assert.Contains(snapshot.Failures, failure => failure.Code == "Test.Failure" && failure.Message == "失败。");
        Assert.Equal(Executor, snapshot.Request.Executor);
        Assert.True(snapshot.Data.IsReportRecorded);
    }

    [Fact(DisplayName = "运行把意外异常映射为失败")]
    public async Task RunMapsAnUnexpectedExceptionToFailure()
    {
        TestRunner runner = new()
        {
            DataValue = new ExecutionData(Report: new ExecutionPayload("test.report.v1", "{\"phase\":\"failed\"}")),
            OnExecute = _ => throw new InvalidOperationException("坏了"),
        };
        NeutralExecution execution = new(new ExecutionId(1), Request(), TestTime.Clock());
        execution.AttachRecordWriter(runner.Log);

        ExecutionRun run = ExecutionRun.Create(execution, Invocation(runner));
        await run.ExecuteAsync();

        ExecutionSnapshot snapshot = execution.Snapshot();
        Assert.Equal(ExecutionState.Failed, snapshot.State);
        Assert.Contains(
            snapshot.Failures,
            failure => failure.Code == ExecutionCoreErrorCodes.Failure && failure.Message == "执行失败：坏了");
        Assert.Equal(Executor, snapshot.Request.Executor);
        Assert.True(snapshot.Data.IsReportRecorded);
    }

    [Fact(DisplayName = "运行把取消映射为已中断")]
    public async Task RunMapsCancellationToInterrupted()
    {
        TestRunner runner = new()
        {
            DataValue = new ExecutionData(Report: new ExecutionPayload("test.report.v1", "{\"phase\":\"interrupted\"}")),
            OnExecute = token => throw new OperationCanceledException(token),
        };
        NeutralExecution execution = new(new ExecutionId(1), Request(), TestTime.Clock());
        execution.AttachRecordWriter(runner.Log);
        execution.Interrupt("测试中断。");

        ExecutionRun run = ExecutionRun.Create(execution, Invocation(runner));
        await run.ExecuteAsync();

        ExecutionSnapshot snapshot = execution.Snapshot();
        Assert.Equal(ExecutionState.Interrupted, snapshot.State);
        Assert.Contains(
            snapshot.Failures,
            failure => failure.Code == ExecutionErrorCodes.Interrupted && failure.Message == "测试中断。");
        Assert.Equal(Executor, snapshot.Request.Executor);
        Assert.True(snapshot.Data.IsReportRecorded);
    }

    [Fact(DisplayName = "执行器不给出报告的执行收口后保留未记录报告")]
    public async Task AnExecutionWithoutAReportKeepsTheNotRecordedReport()
    {
        TestRunner runner = new();
        NeutralExecution execution = new(new ExecutionId(1), Request(), TestTime.Clock());
        execution.AttachRecordWriter(runner.Log);

        ExecutionRun run = ExecutionRun.Create(execution, Invocation(runner));
        await run.ExecuteAsync();

        ExecutionSnapshot snapshot = execution.Snapshot();
        Assert.Equal(ExecutionState.Succeeded, snapshot.State);
        Assert.False(snapshot.Data.IsReportRecorded);
        Assert.Equal(Executor, snapshot.Request.Executor);
    }

    [Fact(DisplayName = "恢复运行附加运行器报告并收口为可读报告")]
    public async Task RestoredRunAttachesTheRunnerReport()
    {
        TestRunner runner = new()
        {
            DataValue = new ExecutionData(Report: new ExecutionPayload("test.report.v1", "{\"phase\":\"succeeded\"}")),
        };
        NeutralExecution execution = new(new ExecutionId(2), Request(), TestTime.Clock());
        execution.AttachRecordWriter(runner.Log);
        ExecutionRestoreContext context = new(
            execution.Id,
            execution.Request,
            Invocation(runner),
            new ExecutionPayload("test.restore.v1", "{}"),
            ExecutionContract.Empty);

        ExecutionInvocation invocation = new(
            execution.Request.Step,
            Executor,
            new TestRestorer(runner),
            EmptyExecutionParameters.Instance);

        ExecutionRun run = ExecutionRun.Restore(execution, invocation, context, new TestRestoreData());
        await run.ExecuteAsync();

        ExecutionSnapshot snapshot = execution.Snapshot();
        Assert.Equal(ExecutionState.Succeeded, snapshot.State);
        Assert.True(snapshot.Data.IsReportRecorded);
        Assert.Equal("test.report.v1", snapshot.Data.Report!.Format);
        Assert.Equal(Executor, snapshot.Request.Executor);
    }

    [Fact(DisplayName = "运行要求执行已附加记录写入口")]
    public async Task RunRequiresARecordWriter()
    {
        TestRunner runner = new();
        NeutralExecution execution = new(new ExecutionId(1), Request(), TestTime.Clock());

        ExecutionRun run = ExecutionRun.Create(execution, Invocation(runner));
        await run.ExecuteAsync();

        ExecutionSnapshot snapshot = execution.Snapshot();
        Assert.Equal(ExecutionState.Failed, snapshot.State);
        Assert.Contains(
            snapshot.Failures,
            failure => failure.Code == ExecutionErrorCodes.Records && failure.Message == "执行 #1 未附加记录写入口。");
        Assert.Null(snapshot.Data.Custom);
    }

    [Fact(DisplayName = "执行器身份不匹配的运行器数据不写入执行")]
    public async Task MismatchedRunnerDataIsNotAdopted()
    {
        TestRunner runner = new()
        {
            ExecutorValue = new ExecutorIdentity("other.executor"),
            DataValue = new ExecutionData(Report: new ExecutionPayload("test.report.v1", "{}")),
        };
        NeutralExecution execution = new(new ExecutionId(1), Request(), TestTime.Clock());
        execution.AttachRecordWriter(runner.Log);

        ExecutionRun run = ExecutionRun.Create(execution, Invocation(runner));
        await run.ExecuteAsync();

        ExecutionSnapshot snapshot = execution.Snapshot();
        Assert.Equal(ExecutionState.Failed, snapshot.State);
        Assert.False(snapshot.Data.IsReportRecorded);
        Assert.Equal(ExecutionData.NotRecordedReportFormat, snapshot.Data.Report!.Format);
    }

    private static ExecutionRequest Request() =>
        new(
            new ExecutionOwnerId("任务"),
            new ExecutionStepId("节点"),
            Executor,
            [],
            [],
            []);

    private static ExecutionInvocation Invocation(IExecutionRunner runner) =>
        new(
            new ExecutionStepId("节点"),
            Executor,
            new TestFactory(runner),
            EmptyExecutionParameters.Instance);

    private static ExecutorIdentity Executor { get; } = new("test.executor");

    private sealed class TestFactory(IExecutionRunner runner) : IExecutionRunnerFactory
    {
        public IExecutionRunner Create(
            IExecutionParameters parameters,
            IExecutionRequestEntry requests) =>
            runner;
    }

    private sealed class TestRestorer(IExecutionRunner runner) : IExecutionRunnerFactory, IExecutionRestorer
    {
        public IExecutionRunner Create(
            IExecutionParameters parameters,
            IExecutionRequestEntry requests) =>
            runner;

        public ErrorOr<IExecutionRestoreData> Prepare(ExecutionRestoreContext context) => new TestRestoreData();

        public IExecutionRunner CreateRestored(
            ExecutionRestoreContext context,
            IExecutionRestoreData data,
            IExecutionRequestEntry requests) =>
            runner;
    }

    private sealed class TestRestoreData : IExecutionRestoreData;

    private sealed class TestRunner : IExecutionRunner
    {
        private readonly TestProcessRecordWriter _recordWriter = new();

        /// <summary>本次执行的过程记录，测试写入条目后读取快照。</summary>
        public TestProcessRecordWriter Log => _recordWriter;

        /// <summary>测试给出的执行数据，缺省只带未记录报告。</summary>
        public ExecutionData DataValue { get; set; } = ExecutionData.Initial;

        public ExecutorIdentity ExecutorValue { get; set; } = ExecutionRunTests.Executor;

        public ExecutorIdentity Executor => ExecutorValue;

        public ExecutionData Data => DataValue;

        public event Action? DataChanged
        {
            add => _ = value;
            remove => _ = value;
        }

        /// <summary>测试设定的执行动作。</summary>
        public Func<CancellationToken, Task<ErrorOr<ExecutionOutput>>> OnExecute { get; set; } =
            _ => Task.FromResult<ErrorOr<ExecutionOutput>>(ExecutionOutput.FromPorts([]));

        public Task<ErrorOr<ExecutionOutput>> ExecuteAsync(
            CancellationToken cancellationToken) =>
            OnExecute(cancellationToken);
    }

    private sealed class TestProcessRecordWriter : IProcessRecordWriter
    {
        private const int SegmentLimit = 4096;
        private readonly List<ProcessRecordEntry> _entries = [];

        public IReadOnlyList<ProcessRecordEntry> Entries => _entries;

        public event ProgressTextHandler? ProgressReported;

        public void AppendEntry(string label, string text, ProcessRecordLevel level = ProcessRecordLevel.Information) =>
            _ = Append(ProcessRecordFormats.Plain, label, text, level);

        public void AppendRecord(string label, string text, ProcessRecordLevel level = ProcessRecordLevel.Information) =>
            _ = Append(ProcessRecordFormats.Plain, label, text, level);

        public void AppendContent(string format, string label, string delta)
        {
            if (_entries.Count > 0
                && _entries[^1].Format == format
                && _entries[^1].Label == label
                && _entries[^1].Text.Length + delta.Length <= SegmentLimit)
            {
                _entries[^1] = _entries[^1] with { Text = _entries[^1].Text + delta };
            }
            else
            {
                _entries.Add(new ProcessRecordEntry(DateTimeOffset.UnixEpoch, ProcessRecordLevel.Information, format, label, delta));
            }
        }

        public void ReportProgress(string text) => ProgressReported?.Invoke(text);

        private ProcessRecordEntry Append(string format, string label, string text, ProcessRecordLevel level)
        {
            ProcessRecordEntry entry = new(DateTimeOffset.UnixEpoch, level, format, label, text);
            _entries.Add(entry);

            return entry;
        }
    }
}