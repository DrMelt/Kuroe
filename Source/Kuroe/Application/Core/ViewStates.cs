using App = Kuroe.Application.Contract;
using CoreExecutionOutputKind = Kuroe.Kernel.Execution.Contract.PortContract.ExecutionOutputKind;
using CoreExecutionOutputOrigin = Kuroe.Kernel.Execution.Contract.PortContract.ExecutionOutputOrigin;
using CoreExecutionPortKind = Kuroe.Kernel.Execution.Contract.PortContract.ExecutionPortKind;
using CoreExecutionReportPhase = Kuroe.Kernel.Execution.Contract.Report.ExecutionReportPhase;
using CoreExecutionState = Kuroe.Kernel.Execution.Contract.State.ExecutionState;
using CoreFlowItemState = Kuroe.Kernel.Presentation.Contract.FlowItemState;
using CoreFlowStartKind = Kuroe.Kernel.Presentation.Contract.FlowStartKind;
using CoreNoticeLevel = Kuroe.Kernel.Execution.Contract.Notice.NoticeLevel;
using CorePendingStepKind = Kuroe.Kernel.TaskModel.Presentation.Contract.PendingStepKind;
using CoreProcessRecordLevel = Kuroe.Kernel.Execution.Contract.Record.ProcessRecordLevel;
using CoreTaskState = Kuroe.Kernel.TaskModel.Contract.TaskState;

namespace Kuroe.Application;

/// <summary>内核枚举到代码接口契约枚举的显式映射：按成员名对应，不依赖枚举数值顺序。</summary>
internal static class ViewStates
{
    /// <summary>任务状态。</summary>
    public static App.TaskState Of(CoreTaskState state) => state switch
    {
        CoreTaskState.Running => App.TaskState.Running,
        CoreTaskState.Blocked => App.TaskState.Blocked,
        CoreTaskState.Paused => App.TaskState.Paused,
        CoreTaskState.Done => App.TaskState.Done,
        CoreTaskState.Terminated => App.TaskState.Terminated,
        _ => throw new InvalidOperationException($"未知任务状态 {state}。"),
    };

    /// <summary>执行状态。</summary>
    public static App.ExecutionState Of(CoreExecutionState state) => state switch
    {
        CoreExecutionState.Queued => App.ExecutionState.Queued,
        CoreExecutionState.Running => App.ExecutionState.Running,
        CoreExecutionState.Succeeded => App.ExecutionState.Succeeded,
        CoreExecutionState.Failed => App.ExecutionState.Failed,
        CoreExecutionState.Interrupted => App.ExecutionState.Interrupted,
        _ => throw new InvalidOperationException($"未知执行状态 {state}。"),
    };

    /// <summary>步骤或分组状态。</summary>
    public static App.FlowItemState Of(CoreFlowItemState state) => state switch
    {
        CoreFlowItemState.Pending => App.FlowItemState.Pending,
        CoreFlowItemState.Running => App.FlowItemState.Running,
        CoreFlowItemState.Blocked => App.FlowItemState.Blocked,
        CoreFlowItemState.Done => App.FlowItemState.Done,
        CoreFlowItemState.Canceled => App.FlowItemState.Canceled,
        _ => throw new InvalidOperationException($"未知流程条目状态 {state}。"),
    };

    /// <summary>开始端口的输入来源。</summary>
    public static App.FlowStartKind Of(CoreFlowStartKind kind) => kind switch
    {
        CoreFlowStartKind.Content => App.FlowStartKind.Content,
        CoreFlowStartKind.Fixed => App.FlowStartKind.Fixed,
        CoreFlowStartKind.Host => App.FlowStartKind.Host,
        CoreFlowStartKind.Automatic => App.FlowStartKind.Automatic,
        _ => throw new InvalidOperationException($"未知开始输入来源 {kind}。"),
    };

    /// <summary>等待步骤种类。</summary>
    public static App.PendingStepKind Of(CorePendingStepKind kind) => kind switch
    {
        CorePendingStepKind.Input => App.PendingStepKind.Input,
        CorePendingStepKind.Approve => App.PendingStepKind.Approve,
        _ => throw new InvalidOperationException($"未知等待步骤种类 {kind}。"),
    };

    /// <summary>过程记录级别。</summary>
    public static App.ProcessRecordLevel Of(CoreProcessRecordLevel level) => level switch
    {
        CoreProcessRecordLevel.Information => App.ProcessRecordLevel.Information,
        CoreProcessRecordLevel.Warning => App.ProcessRecordLevel.Warning,
        CoreProcessRecordLevel.Error => App.ProcessRecordLevel.Error,
        _ => throw new InvalidOperationException($"未知过程记录级别 {level}。"),
    };

    /// <summary>通知级别。</summary>
    public static App.NoticeLevel Of(CoreNoticeLevel level) => level switch
    {
        CoreNoticeLevel.Information => App.NoticeLevel.Information,
        CoreNoticeLevel.Warning => App.NoticeLevel.Warning,
        CoreNoticeLevel.Error => App.NoticeLevel.Error,
        _ => throw new InvalidOperationException($"未知通知级别 {level}。"),
    };

    /// <summary>执行端口种类。</summary>
    public static App.ExecutionPortKind Of(CoreExecutionPortKind kind) => kind switch
    {
        CoreExecutionPortKind.Text => App.ExecutionPortKind.Text,
        CoreExecutionPortKind.Context => App.ExecutionPortKind.Context,
        CoreExecutionPortKind.Signal => App.ExecutionPortKind.Signal,
        _ => throw new InvalidOperationException($"未知执行端口种类 {kind}。"),
    };

    /// <summary>执行端口的产出方。</summary>
    public static App.ExecutionOutputOrigin Of(CoreExecutionOutputOrigin origin) => origin switch
    {
        CoreExecutionOutputOrigin.Contract => App.ExecutionOutputOrigin.Contract,
        CoreExecutionOutputOrigin.Executor => App.ExecutionOutputOrigin.Executor,
        _ => throw new InvalidOperationException($"未知执行端口产出方 {origin}。"),
    };

    /// <summary>执行产出的形态。</summary>
    public static App.ExecutionOutputKind Of(CoreExecutionOutputKind kind) => kind switch
    {
        CoreExecutionOutputKind.Ports => App.ExecutionOutputKind.Ports,
        CoreExecutionOutputKind.Content => App.ExecutionOutputKind.Content,
        _ => throw new InvalidOperationException($"未知执行产出形态 {kind}。"),
    };

    /// <summary>执行器报告给出的执行阶段。</summary>
    public static App.ExecutionReportPhase Of(CoreExecutionReportPhase phase) => phase switch
    {
        CoreExecutionReportPhase.Started => App.ExecutionReportPhase.Started,
        CoreExecutionReportPhase.Succeeded => App.ExecutionReportPhase.Succeeded,
        CoreExecutionReportPhase.Failed => App.ExecutionReportPhase.Failed,
        CoreExecutionReportPhase.Interrupted => App.ExecutionReportPhase.Interrupted,
        _ => throw new InvalidOperationException($"未知执行报告阶段 {phase}。"),
    };
}
