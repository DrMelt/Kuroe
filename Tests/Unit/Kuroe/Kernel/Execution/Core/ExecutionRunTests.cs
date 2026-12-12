using ErrorOr;
using Xunit;
using NeutralExecution = Kuroe.Kernel.Execution.ExecutionInstance;
using Kuroe.Kernel.Execution.Shared.Contract;
using Kuroe.Kernel.Execution.Shared.Identity;
using Kuroe.Kernel.Execution.Shared.Records;
using Kuroe.Kernel.Execution.Shared.Ports;
using Kuroe.Kernel.Execution.Shared.Report;
using Kuroe.Kernel.Execution.Shared.Request;
using Kuroe.Kernel.Execution.Shared.Restore;
using Kuroe.Kernel.Execution.Shared.Runtime;
using Kuroe.Kernel.Execution.Shared.State;
using Kuroe.Kernel.Execution.Shared.Usage;

namespace Kuroe.Kernel.Execution.Tests;

/// <summary>执行包裹：建立运行器、附加过程记录与用量来源、收口与异常映射。</summary>
public sealed class ExecutionRunTests
{
    [Fact(DisplayName = "运行附加运行器来源并收口成功")]
    public async Task Run_attaches_runner_sources_and_settles_success()
    {
        TestRunner runner = new()
        {
            Usage = new ExecutionUsage(1, 0, new TokenUsage(10, 2, 12, null, null)),
            RestoreData = new ExecutionRestoreState("test", "data"),
            Report = new ExecutionReport(Executor, "test.report.v1", "{\"phase\":\"succeeded\"}"),
        };
        runner.OnExecute = _ =>
        {
            runner.Log.AppendEntry("测试", "运行");

            return Task.FromResult<ErrorOr<ExecutionOutput>>(ExecutionOutput.FromPorts([]));
        };
        NeutralExecution execution = new(new ExecutionId(1), Request(), TimeProvider.System);
        execution.AttachRecordWriter(runner.Log);

        ExecutionRun run = ExecutionRun.Create(execution, Invocation(runner));
        await run.ExecuteAsync();

        ExecutionSnapshot snapshot = execution.Snapshot();
        Assert.Equal(ExecutionState.Succeeded, snapshot.State);
        Assert.Equal("运行", Assert.Single(runner.Log.Entries).Text);
        Assert.Equal(runner.Usage, snapshot.Usage);
        Assert.Equal(runner.RestoreData, snapshot.RestoreData);
        Assert.Equal(runner.Report, snapshot.Report);
    }

    [Fact(DisplayName = "运行把运行器错误记录为失败")]
    public async Task Run_records_a_runner_error_as_failure()
    {
        TestRunner runner = new()
        {
            Report = new ExecutionReport(Executor, "test.report.v1", "{\"phase\":\"failed\"}"),
            OnExecute = _ => Task.FromResult<ErrorOr<ExecutionOutput>>(
                Error.Failure("Test.Failure", "失败。")),
        };
        NeutralExecution execution = new(new ExecutionId(1), Request(), TimeProvider.System);
        execution.AttachRecordWriter(runner.Log);

        ExecutionRun run = ExecutionRun.Create(execution, Invocation(runner));
        await run.ExecuteAsync();

        ExecutionSnapshot snapshot = execution.Snapshot();
        Assert.Equal(ExecutionState.Failed, snapshot.State);
        Assert.Contains("失败。", snapshot.Failures);
        Assert.Equal(Executor, snapshot.Report.Executor);
        Assert.True(snapshot.Report.IsRecorded);
    }

    [Fact(DisplayName = "运行把意外异常映射为失败")]
    public async Task Run_maps_an_unexpected_exception_to_failure()
    {
        TestRunner runner = new()
        {
            Report = new ExecutionReport(Executor, "test.report.v1", "{\"phase\":\"failed\"}"),
            OnExecute = _ => throw new InvalidOperationException("坏了"),
        };
        NeutralExecution execution = new(new ExecutionId(1), Request(), TimeProvider.System);
        execution.AttachRecordWriter(runner.Log);

        ExecutionRun run = ExecutionRun.Create(execution, Invocation(runner));
        await run.ExecuteAsync();

        ExecutionSnapshot snapshot = execution.Snapshot();
        Assert.Equal(ExecutionState.Failed, snapshot.State);
        Assert.Contains("执行失败：坏了", snapshot.Failures);
        Assert.Equal(Executor, snapshot.Report.Executor);
        Assert.True(snapshot.Report.IsRecorded);
    }

    [Fact(DisplayName = "运行把取消映射为已中断")]
    public async Task Run_maps_cancellation_to_interrupted()
    {
        TestRunner runner = new()
        {
            Report = new ExecutionReport(Executor, "test.report.v1", "{\"phase\":\"interrupted\"}"),
            OnExecute = token => throw new OperationCanceledException(token),
        };
        NeutralExecution execution = new(new ExecutionId(1), Request(), TimeProvider.System);
        execution.AttachRecordWriter(runner.Log);
        execution.Interrupt("测试中断。");

        ExecutionRun run = ExecutionRun.Create(execution, Invocation(runner));
        await run.ExecuteAsync();

        ExecutionSnapshot snapshot = execution.Snapshot();
        Assert.Equal(ExecutionState.Interrupted, snapshot.State);
        Assert.Contains("测试中断。", snapshot.Failures);
        Assert.Equal(Executor, snapshot.Report.Executor);
        Assert.True(snapshot.Report.IsRecorded);
    }

    [Fact(DisplayName = "执行器不给出报告的执行收口后保留未记录报告")]
    public async Task An_execution_without_a_report_keeps_the_not_recorded_report()
    {
        TestRunner runner = new();
        NeutralExecution execution = new(new ExecutionId(1), Request(), TimeProvider.System);
        execution.AttachRecordWriter(runner.Log);

        ExecutionRun run = ExecutionRun.Create(execution, Invocation(runner));
        await run.ExecuteAsync();

        ExecutionSnapshot snapshot = execution.Snapshot();
        Assert.Equal(ExecutionState.Succeeded, snapshot.State);
        Assert.False(snapshot.Report.IsRecorded);
        Assert.Equal(Executor, snapshot.Report.Executor);
    }

    [Fact(DisplayName = "恢复运行附加运行器报告并收口为可读报告")]
    public async Task Restored_run_attaches_the_runner_report()
    {
        TestRunner runner = new()
        {
            Report = new ExecutionReport(Executor, "test.report.v1", "{\"phase\":\"succeeded\"}"),
        };
        NeutralExecution execution = new(new ExecutionId(2), Request(), TimeProvider.System);
        execution.AttachRecordWriter(runner.Log);
        ExecutionRestoreContext context = new(
            execution.Id,
            execution.Request,
            Invocation(runner),
            new ExecutionRestoreState("test.restore.v1", "{}"),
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
        Assert.True(snapshot.Report.IsRecorded);
        Assert.Equal("test.report.v1", snapshot.Report.Format);
        Assert.Equal(Executor, snapshot.Report.Executor);
    }

    [Fact(DisplayName = "运行要求执行已附加记录写入口")]
    public async Task Run_requires_a_record_writer()
    {
        TestRunner runner = new();
        NeutralExecution execution = new(new ExecutionId(1), Request(), TimeProvider.System);

        ExecutionRun run = ExecutionRun.Create(execution, Invocation(runner));
        await run.ExecuteAsync();

        ExecutionSnapshot snapshot = execution.Snapshot();
        Assert.Equal(ExecutionState.Failed, snapshot.State);
        Assert.Contains("执行 #1 未附加记录写入口。", snapshot.Failures);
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

    private sealed class TestRunner : IExecutionRunner, IExecutionUsageSource, IExecutionRestoreDataSource
    {
        private readonly TestProcessRecordWriter _recordWriter = new();

        /// <summary>本次执行的过程记录，测试写入条目后读取快照。</summary>
        public TestProcessRecordWriter Log => _recordWriter;

        /// <summary>测试给出的报告，缺省为未记录，收口前的快照即为此值。</summary>
        public ExecutionReport Report { get; set; } = ExecutionReport.NotRecorded(Executor);

        public event Action? ReportChanged
        {
            add => _ = value;
            remove => _ = value;
        }

        /// <summary>测试设定的执行动作。</summary>
        public Func<CancellationToken, Task<ErrorOr<ExecutionOutput>>> OnExecute { get; set; } =
            _ => Task.FromResult<ErrorOr<ExecutionOutput>>(ExecutionOutput.FromPorts([]));

        public ExecutionUsage Usage { get; set; } = ExecutionUsage.None;

        public ExecutionRestoreState? RestoreData { get; set; }

        public event Action? RestoreDataChanged
        {
            add => _ = value;
            remove => _ = value;
        }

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