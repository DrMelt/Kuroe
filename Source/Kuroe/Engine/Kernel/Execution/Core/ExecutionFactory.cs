using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.Request;
using Kuroe.Kernel.Execution.Contract.Restore;
using Kuroe.Kernel.Execution.Contract.State;



namespace Kuroe.Kernel.Execution;

/// <summary>执行实例的建立入口。状态迁移仍只由执行核完成。</summary>
internal static class ExecutionFactory
{
    /// <summary>建立一个排队中的执行。</summary>
    public static IExecution Create(ExecutionId id, ExecutionRequest request, TimeProvider time) =>
        new ExecutionInstance(id, request, time);

    /// <summary>按存档数据重建一次执行。</summary>
    public static IExecution Restore(ExecutionRestorePlan plan, TimeProvider time) =>
        ExecutionInstance.Restore(
            plan.Id,
            plan.Request,
            plan.CreatedAt,
            plan.State,
            string.Empty,
            plan.StartedAt,
            plan.FinishedAt,
            plan.Failures,
            plan.Usage,
            plan.RestoreData,
            plan.Outputs,
            plan.Report,
            plan.ContinuedFrom,
            time);
}