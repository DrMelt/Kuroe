using Kuroe.Kernel.Execution.Contract.Data;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.Output;
using Kuroe.Kernel.Execution.Contract.Request;
using Kuroe.Kernel.Execution.Contract.State;

namespace Kuroe.TestSupport;

/// <summary>执行快照替身：只带执行器身份与执行数据，供表现提供者的用例构造输入。</summary>
public static class ExecutionSnapshots
{
    /// <summary>构造一份带给定执行器身份与执行数据的执行快照。</summary>
    /// <param name="executor">执行请求上的执行器身份。</param>
    /// <param name="data">快照上的执行数据，未给出时只带未记录报告。</param>
    public static ExecutionSnapshot With(
        ExecutorIdentity executor,
        ExecutionData? data = null) =>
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
            (data ?? ExecutionData.Initial).Normalize(),
            ExecutionOutputState.Empty,
            null);
}
