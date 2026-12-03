using Xunit;
using Kuroe.Kernel.Execution.Shared.Contract;
using Kuroe.Kernel.Execution.Shared.Identity;
using Kuroe.Kernel.Execution.Shared.Ports;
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
            ExecutionState.Succeeded,
            "完成",
            DateTimeOffset.UnixEpoch,
            DateTimeOffset.UnixEpoch,
            DateTimeOffset.UnixEpoch,
            [],
            new ExecutionUsageRecord(1, 0, new TokenUsageRecord(10, 5, 15, null, null), 10),
            [new ExecutionInputRecord(port, "start:目标", "目标内容")],
            new ExecutionRestoreRecord("test", "state"),
            new ExecutionId(2),
            new ExecutionContractRecord(
                new Dictionary<ExecutionPortName, ExecutionOutputValue>
                {
                    [port] = new(port, "完成"),
                }));

        Assert.Equal(new ExecutionStepId("整体/计划"), record.Step);
        Assert.Equal("start:目标", Assert.Single(record.Inputs).Source);
        ExecutionContractRecord contract = record.Contract
            ?? throw new InvalidOperationException("记录没有执行契约。");
        IReadOnlyDictionary<ExecutionPortName, ExecutionOutputValue> outputs = contract.Outputs
            ?? throw new InvalidOperationException("契约没有产出。");
        Assert.Equal("完成", outputs[port].Text);
        Assert.Equal(10, record.Usage.Tokens.Input);
    }

    [Fact(DisplayName = "记录省略缺失的恢复与契约")]
    public void Record_omits_absent_restore_and_contract()
    {
        ExecutionRecord record = new(
            new ExecutionId(1),
            new ExecutionStepId("步骤"),
            ExecutionState.Queued,
            "",
            DateTimeOffset.UnixEpoch,
            null,
            null,
            [],
            new ExecutionUsageRecord(0, 0, new TokenUsageRecord(null, null, null, null, null), null),
            []);

        Assert.Null(record.RestoreData);
        Assert.Null(record.Contract);
        Assert.Null(record.StartedAt);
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

    [Fact(DisplayName = "捕获保留最终端口结果")]
    public void Capture_keeps_the_final_output()
    {
        ExecutionPortName port = new("结论");
        ExecutionSnapshot snapshot = Snapshot(
            new ExecutionInputValue(new ExecutionPortName("输入"), "内容", "来源"),
            ExecutionOutput.FromPorts([new ExecutionOutputValue(port, "完成")]));

        ExecutionRecord record = snapshot.CaptureRecord();

        Assert.Equal("完成", Assert.Single(record.Output?.Values ?? []).Text);
    }
    private static ExecutionSnapshot Snapshot(ExecutionInputValue input, ExecutionOutput? output = null) => new(
        new ExecutionId(4),
        new ExecutionRequest(
            new ExecutionOwnerId("task"),
            new ExecutionStepId("step"),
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
        ExecutionContract.Empty,
        output,
        null);
}
