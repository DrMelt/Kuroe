using Xunit;
using Kuroe.Kernel.Execution.Shared.Contract;
using Kuroe.Kernel.Execution.Shared.Identity;
using Kuroe.Kernel.Execution.Shared.Output;
using Kuroe.Kernel.Execution.Shared.Ports;
using Kuroe.Kernel.Execution.Shared.Report;
using Kuroe.Kernel.Execution.Shared.Request;
using Kuroe.Kernel.Execution.Shared.State;
using Kuroe.Kernel.Execution.Shared.Usage;

namespace Kuroe.Kernel.Execution.Records.Shared.Tests;

/// <summary>中性执行记录的形状与取值。</summary>
public sealed class ExecutionRecordTests
{
    [Fact(DisplayName = "记录保留中性执行端口与来源")]
    public void Record_keeps_neutral_execution_ports_and_sources()
    {
        ExecutionPortName port = new("结论");
        ExecutionRecord record = new(
            new ExecutionId(3),
            new ExecutionStepId("整体/计划"),
            Executor,
            ExecutionState.Succeeded,
            "完成",
            DateTimeOffset.UnixEpoch,
            DateTimeOffset.UnixEpoch,
            DateTimeOffset.UnixEpoch,
            [],
            new ExecutionUsageRecord(1, 0, new TokenUsageRecord(10, 5, 15, null, null), 10),
            [new ExecutionInputRecord(port, "start:目标", "目标内容")],
            new ExecutionRestoreRecord("test", "state"),
            new ExecutionOutputStateRecord(
                new Dictionary<ExecutionPortName, ExecutionOutputValue>
                {
                    [port] = new(port, "完成"),
                }),
            Recorded,
            new ExecutionId(2));

        Assert.Equal(new ExecutionStepId("整体/计划"), record.Step);
        Assert.Equal("start:目标", Assert.Single(record.Inputs).Source);
        ExecutionOutputStateRecord outputs = record.Outputs
            ?? throw new InvalidOperationException("记录没有输出状态。");
        IReadOnlyDictionary<ExecutionPortName, ExecutionOutputValue> contract = outputs.ContractOutputs
            ?? throw new InvalidOperationException("契约段没有产出。");
        Assert.Equal("完成", contract[port].Text);
        Assert.Equal(10, record.Usage.Tokens.Input);
        Assert.Equal(Executor, record.Executor);
        Assert.Equal(Recorded, record.Report);
    }

    [Fact(DisplayName = "记录省略缺失的恢复与输出状态")]
    public void Record_omits_absent_restore_and_outputs()
    {
        ExecutionRecord record = new(
            new ExecutionId(1),
            new ExecutionStepId("步骤"),
            Executor,
            ExecutionState.Queued,
            "",
            DateTimeOffset.UnixEpoch,
            null,
            null,
            [],
            new ExecutionUsageRecord(0, 0, new TokenUsageRecord(null, null, null, null, null), null),
            [],
            null,
            null,
            Recorded,
            null);

        Assert.Null(record.RestoreData);
        Assert.Null(record.Outputs);
        Assert.Null(record.StartedAt);
    }

    [Fact(DisplayName = "捕获写出执行器身份与报告")]
    public void Capture_writes_the_executor_and_the_report()
    {
        ExecutionSnapshot snapshot = Snapshot(new ExecutionInputValue(
            new ExecutionPortName("输入"),
            "内容",
            "来源"));

        ExecutionRecord record = snapshot.CaptureRecord();

        Assert.Equal(Executor, record.Executor);
        Assert.Equal(Recorded, record.Report);
        Assert.True(record.Report.IsRecorded);
    }

    [Fact(DisplayName = "捕获保留未记录报告")]
    public void Capture_keeps_the_not_recorded_report()
    {
        ExecutionSnapshot snapshot = Snapshot(
            new ExecutionInputValue(new ExecutionPortName("输入"), "内容", "来源")) with
        {
            Report = ExecutionReport.NotRecorded(Executor),
        };

        ExecutionRecord record = snapshot.CaptureRecord();

        Assert.Equal(Executor, record.Executor);
        Assert.False(record.Report.IsRecorded);
        Assert.Equal(ExecutionReport.NotRecordedFormat, record.Report.Format);
    }

    [Fact(DisplayName = "捕获拒绝执行器身份与报告身份不一致")]
    public void Capture_rejects_a_report_from_another_executor()
    {
        ExecutionSnapshot snapshot = Snapshot(
            new ExecutionInputValue(new ExecutionPortName("输入"), "内容", "来源")) with
        {
            Report = new ExecutionReport(new ExecutorIdentity("test.executor.other"), "test.report.v1", "{}"),
        };

        Assert.Throws<InvalidOperationException>(() => snapshot.CaptureRecord());
    }

    [Fact(DisplayName = "捕获优先使用来源标识")]
    public void Capture_prefers_the_source_key()
    {
        ExecutionSnapshot snapshot = Snapshot(new ExecutionInputValue(
            new ExecutionPortName("输入"),
            "内容",
            "显示来源",
            "execution:1:节点:端口"));

        ExecutionRecord record = snapshot.CaptureRecord();

        Assert.Equal("execution:1:节点:端口", Assert.Single(record.Inputs).Source);
    }

    [Fact(DisplayName = "捕获回退到展示来源")]
    public void Capture_falls_back_to_the_display_source()
    {
        ExecutionSnapshot snapshot = Snapshot(new ExecutionInputValue(
            new ExecutionPortName("输入"),
            "内容",
            "显示来源"));

        ExecutionRecord record = snapshot.CaptureRecord();

        Assert.Equal("显示来源", Assert.Single(record.Inputs).Source);
    }

    [Fact(DisplayName = "捕获按段保留输出状态")]
    public void Capture_keeps_each_output_section()
    {
        ExecutionPortName contractPort = new("结论");
        ExecutionPortName executorPort = new("固定");
        ExecutionOutputState outputs = new(
            ExecutionOutputCache.Empty
                .WriteTo(ExecutionOutputOrigin.Contract, [new ExecutionOutputValue(contractPort, "契约产出")])
                .WriteTo(ExecutionOutputOrigin.Executor, [new ExecutionOutputValue(executorPort, "执行器产出")]));

        ExecutionOutputStateRecord record = Snapshot(
            new ExecutionInputValue(new ExecutionPortName("输入"), "内容", "来源"),
            outputs).CaptureRecord().Outputs
            ?? throw new InvalidOperationException("记录没有输出状态。");

        IReadOnlyDictionary<ExecutionPortName, ExecutionOutputValue> contract =
            record.ContractOutputs ?? throw new InvalidOperationException("契约段没有产出。");
        IReadOnlyDictionary<ExecutionPortName, ExecutionOutputValue> executor =
            record.ExecutorOutputs ?? throw new InvalidOperationException("执行器段没有产出。");
        Assert.Equal("契约产出", contract[contractPort].Text);
        Assert.Equal("执行器产出", executor[executorPort].Text);
        Assert.Null(record.CannotComplete);
    }
    [Fact(DisplayName = "捕获保留无法完成上报")]
    public void Capture_keeps_the_cannot_complete_report()
    {
        ExecutionOutputState outputs = new(ExecutionOutputCache.Empty, new CannotCompleteReport("缺少资料"));

        ExecutionOutputStateRecord record = Snapshot(
            new ExecutionInputValue(new ExecutionPortName("输入"), "内容", "来源"),
            outputs).CaptureRecord().Outputs
            ?? throw new InvalidOperationException("记录没有输出状态。");

        Assert.Equal("缺少资料", record.CannotComplete?.Reason);
        Assert.Null(record.ContractOutputs);
        Assert.Null(record.ExecutorOutputs);
    }

    [Fact(DisplayName = "没有产出也没有上报时不写输出状态")]
    public void Capture_omits_an_empty_output_state() =>
        Assert.Null(Snapshot(new ExecutionInputValue(new ExecutionPortName("输入"), "内容", "来源")).CaptureRecord().Outputs);

    private static ExecutorIdentity Executor { get; } = new("test.executor");

    private static ExecutionReport Recorded { get; } =
        new(Executor, "test.report.v1", """{"phase":"succeeded"}""");

    private static ExecutionSnapshot Snapshot(ExecutionInputValue input, ExecutionOutputState? outputs = null) => new(
        new ExecutionId(4),
        new ExecutionRequest(
            new ExecutionOwnerId("task"),
            new ExecutionStepId("step"),
            Executor,
            [],
            [input],
            []),
        ExecutionState.Queued,
        string.Empty,
        DateTimeOffset.UnixEpoch,
        null,
        null,
        [],
        [],
        ExecutionUsage.None,
        null,
        outputs ?? ExecutionOutputState.Empty,
        Recorded,
        null);
}