using Kuroe.Application.Contract;
using Xunit;

namespace Kuroe.Application.Tests;

/// <summary>内核枚举到代码接口契约枚举的显式映射：每个成员按名称映射，结果名称与来源一致。</summary>
public sealed class ViewStatesTests
{
    [Fact(DisplayName = "任务状态与执行状态逐成员按名称映射")]
    public void TaskAndExecutionStatesMapByName()
    {
        AssertAll<Kernel.TaskModel.Contract.TaskState, TaskState>(ViewStates.Of);
        AssertAll<Kernel.Execution.Contract.State.ExecutionState, ExecutionState>(ViewStates.Of);
    }

    [Fact(DisplayName = "流程条目状态与开始输入来源逐成员按名称映射")]
    public void FlowStatesMapByName()
    {
        AssertAll<Kernel.Presentation.Contract.FlowItemState, FlowItemState>(ViewStates.Of);
        AssertAll<Kernel.Presentation.Contract.FlowStartKind, FlowStartKind>(ViewStates.Of);
    }

    [Fact(DisplayName = "等待种类、过程记录级别与通知级别逐成员按名称映射")]
    public void RecordAndStepKindsMapByName()
    {
        AssertAll<Kernel.TaskModel.Presentation.Contract.PendingStepKind, PendingStepKind>(ViewStates.Of);
        AssertAll<Kernel.Execution.Contract.Record.ProcessRecordLevel, ProcessRecordLevel>(ViewStates.Of);
        AssertAll<Kernel.Execution.Contract.Notice.NoticeLevel, NoticeLevel>(ViewStates.Of);
    }

    [Fact(DisplayName = "执行端口种类、产出方、产出形态与报告阶段逐成员按名称映射")]
    public void ExecutionKindsMapByName()
    {
        AssertAll<Kernel.Execution.Contract.PortContract.ExecutionPortKind, ExecutionPortKind>(ViewStates.Of);
        AssertAll<Kernel.Execution.Contract.PortContract.ExecutionOutputOrigin, ExecutionOutputOrigin>(ViewStates.Of);
        AssertAll<Kernel.Execution.Contract.PortContract.ExecutionOutputKind, ExecutionOutputKind>(ViewStates.Of);
        AssertAll<Kernel.Execution.Contract.Report.ExecutionReportPhase, ExecutionReportPhase>(ViewStates.Of);
    }

    private static void AssertAll<TSource, TTarget>(Func<TSource, TTarget> map)
        where TSource : struct, Enum
        where TTarget : struct, Enum
    {
        TSource[] sourceMembers = Enum.GetValues<TSource>();
        Assert.NotEmpty(sourceMembers);
        Assert.Equal(typeof(TSource).GetEnumNames().Length, typeof(TTarget).GetEnumNames().Length);
        foreach (TSource member in sourceMembers)
        {
            TTarget mapped = map(member);
            Assert.Equal(member.ToString(), mapped.ToString());
        }
    }
}
