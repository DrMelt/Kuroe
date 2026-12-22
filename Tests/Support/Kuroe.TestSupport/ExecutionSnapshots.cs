using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.Output;
using Kuroe.Kernel.Execution.Contract.Report;
using Kuroe.Kernel.Execution.Contract.Request;
using Kuroe.Kernel.Execution.Contract.State;
using Kuroe.Kernel.Execution.Contract.Usage;

namespace Kuroe.TestSupport;

/// <summary>执行快照替身：只带执行器身份与执行报告，供执行报告解码器的用例构造输入。</summary>
public static class ExecutionSnapshots
{
    /// <summary>构造一份带给定执行器身份、报告与用量的执行快照。</summary>
    /// <param name="executor">执行请求上的执行器身份。</param>
    /// <param name="report">快照上的执行报告。</param>
    /// <param name="usage">执行用量，未给出时为空。</param>
    public static ExecutionSnapshot With(
        ExecutorIdentity executor,
        ExecutionReport report,
        ExecutionUsage? usage = null) =>
        new(
            new ExecutionId(1),
            new ExecutionRequest(
                new ExecutionOwnerId("task-1"),
                new ExecutionStepId("节点甲"),
                executor,
                [],
                [],
                []),
            ExecutionState.Succeeded,
            string.Empty,
            new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
            null,
            null,
            [],
            usage ?? ExecutionUsage.None,
            null,
            ExecutionOutputState.Empty,
            report,
            null);
}