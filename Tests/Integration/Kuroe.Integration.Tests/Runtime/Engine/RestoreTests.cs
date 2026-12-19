using Kuroe.Kernel.TaskModel.Runtime;
using Kuroe.FlowDescription.Definition.Contract.Model;
using Kuroe.Kernel.TaskModel.Contract;
using Xunit;

namespace Kuroe.Integration.Tests.Runtime.Engine;

/// <summary>可恢复的中断：收口后自动暂停，恢复时从记录继续；恢复数据持久保留，恢复可用性不由控制动作改变。</summary>
public sealed class RestoreTests
{
    [Fact(DisplayName = "可恢复失败暂停任务恢复时继续")]
    public void ARestorableFailurePausesTheTaskAndResumeRestores()
    {
        using TestEnvironment environment = TestEnvironment.Create(TestFlows.PortFlow);
        environment.Runner.RestoreData = new Kernel.Execution.Contract.Restore.ExecutionRestoreState("test", "state");
        environment.Runner.FailsWhen = _ => true;

        TaskId id = environment.Submit("目标");
        TaskSnapshot paused = environment.Settle(id);

        Assert.Equal(TaskState.Paused, paused.State);
        FlowStepView blocked = Assert.Single(
            paused.View.Steps,
            step => step.State == FlowItemState.Blocked);
        Assert.True(blocked.CanRestore);

        environment.Runner.FailsWhen = null;
        environment.Tasks.ResumeTask(id).ThrowIfError();
        TaskSnapshot done = environment.Wait(id, snapshot => snapshot.State == TaskState.Done);

        Assert.Equal(TaskState.Done, done.State);
        Assert.True(environment.Runner.Starts.Count >= 2, $"启动次数为 {environment.Runner.Starts.Count}。");
        Assert.NotNull(environment.Runner.Starts[1]);
        Assert.Equal(environment.Runner.Started[0].Id, environment.Runner.Started[1].Snapshot().ContinuedFrom);
    }

    [Fact(DisplayName = "重启加载未完成任务为暂停并恢复继续")]
    public async Task RestartLoadsAnUnfinishedTaskPausedAndResumeContinues()
    {
        using TestEnvironment first = TestEnvironment.Create(TestFlows.PortFlow, persistTasks: true);
        first.Runner.Gate.HoldAll();
        TaskId id = first.Submit("目标");
        first.Wait(id, snapshot => snapshot.LiveExecutions > 0);
        await first.Tasks.ShutdownAsync();

        using TestEnvironment second = TestEnvironment.Create(
            TestFlows.PortFlow,
            seedCatalog: false,
            persistTasks: true,
            root: first.Root,
            files: first.Files,
            leases: first.Leases);
        TaskSnapshot loaded = second.Snapshot(id);

        Assert.Equal(TaskState.Paused, loaded.State);
        Assert.Equal(0, loaded.LiveExecutions);

        second.Tasks.ResumeTask(id).ThrowIfError();
        TaskSnapshot done = second.Wait(id, snapshot => snapshot.State == TaskState.Done);

        Assert.Equal(TaskState.Done, done.State);
        Assert.Equal(2, done.View.Steps[0].Executions.Count);
        Assert.Equal(ExecutionState.Interrupted, done.View.Steps[0].Executions[0].State);
    }

    [Fact(DisplayName = "重启加载带恢复数据的中断任务并沿用来源执行")]
    public async Task RestartLoadsARestorableInterruptionAndResumeRestoresTheSource()
    {
        using TestEnvironment first = TestEnvironment.Create(TestFlows.PortFlow, persistTasks: true);
        first.Runner.RestoreData = new Kernel.Execution.Contract.Restore.ExecutionRestoreState("test", "state");
        first.Runner.Gate.HoldAll();
        TaskId id = first.Submit("目标");
        first.Wait(id, snapshot => snapshot.LiveExecutions > 0);
        ExecutionId source = first.Registry.Find(id).ThrowIfError().Executions[0].Id;
        await first.Tasks.ShutdownAsync();

        using TestEnvironment second = TestEnvironment.Create(
            TestFlows.PortFlow,
            seedCatalog: false,
            persistTasks: true,
            root: first.Root,
            files: first.Files,
            leases: first.Leases);
        TaskSnapshot loaded = second.Snapshot(id);

        Assert.Equal(TaskState.Paused, loaded.State);
        Assert.True(Assert.Single(loaded.View.Steps, step => step.State == FlowItemState.Blocked).CanRestore);

        second.Tasks.ResumeTask(id).ThrowIfError();
        TaskSnapshot done = second.Wait(id, snapshot => snapshot.State == TaskState.Done);

        Assert.Equal(TaskState.Done, done.State);
        WorkTask restored = second.Registry.Find(id).ThrowIfError();
        Assert.Contains(restored.Executions, execution => execution.Snapshot().ContinuedFrom == source);
    }

    [Fact(DisplayName = "成功执行保留恢复数据")]
    public void ASuccessfulExecutionKeepsRestoreData()
    {
        using TestEnvironment environment = TestEnvironment.Create(TestFlows.PortFlow);
        environment.Runner.RestoreData = new Kernel.Execution.Contract.Restore.ExecutionRestoreState("test", "state");

        TaskId id = environment.Submit("目标");
        TaskSnapshot done = environment.Wait(id, snapshot => snapshot.State == TaskState.Done);

        Assert.Equal(TaskState.Done, done.State);
        ExecutionSnapshot execution = environment.GraphExecution(
            new ExecutionId(environment.Registry.Find(id).ThrowIfError().Executions[0].Id.Value))
            .Snapshot();
        Assert.Equal(ExecutionState.Succeeded, execution.State);
        Assert.True(execution.HasRestoreData);
    }

    [Fact(DisplayName = "恢复失败可从来源数据重试")]
    public void AFailedRestoreCanRetryFromTheSourceData()
    {
        using TestEnvironment environment = TestEnvironment.Create(TestFlows.PortFlow);
        environment.Runner.RestoreData = new Kernel.Execution.Contract.Restore.ExecutionRestoreState("test", "state");
        environment.Runner.FailsWhen = _ => true;

        TaskId id = environment.Submit("目标");
        environment.Wait(id, snapshot => snapshot.State == TaskState.Paused);

        environment.Runner.RestoreData = null;
        environment.Tasks.ResumeTask(id).ThrowIfError();
        environment.Wait(id, snapshot => snapshot.State == TaskState.Paused);

        environment.Runner.FailsWhen = null;
        environment.Tasks.ResumeTask(id).ThrowIfError();
        TaskSnapshot done = environment.Wait(id, snapshot => snapshot.State == TaskState.Done);

        Assert.Equal(TaskState.Done, done.State);
        Assert.True(environment.Runner.Starts.Count >= 3, $"启动次数为 {environment.Runner.Starts.Count}。");
        Assert.NotNull(environment.Runner.Starts[2]);
    }

    [Fact(DisplayName = "不可恢复的失败保持阻塞")]
    public void ANonRestorableFailureStaysBlocked()
    {
        using TestEnvironment environment = TestEnvironment.Create(TestFlows.PortFlow);
        environment.Runner.FailsWhen = _ => true;

        TaskId id = environment.Submit("目标");
        TaskSnapshot blocked = environment.Settle(id);

        Assert.Equal(TaskState.Blocked, blocked.State);
        Assert.False(Assert.Single(blocked.View.Steps, step => step.State == FlowItemState.Blocked).CanRestore);
        environment.Tasks.ResumeTask(id).AssertErrorCode(FlowErrorCodes.TaskNotPaused);
    }

    [Fact(DisplayName = "停止执行中断并保留恢复数据")]
    public void StoppingAnExecutionInterruptsItAndKeepsTheRestoreData()
    {
        using TestEnvironment environment = TestEnvironment.Create(TestFlows.PortFlow);
        environment.Runner.RestoreData = new Kernel.Execution.Contract.Restore.ExecutionRestoreState("test", "state");
        environment.Runner.Gate.HoldAll();

        TaskId id = environment.Submit("目标");
        environment.Wait(id, snapshot => snapshot.Executions
            .Any(entry => entry.State == ExecutionState.Running));
        ExecutionId execution = environment.Registry.LiveExecutions()
            .Single(entry => entry.State == ExecutionState.Running).Id;

        environment.Tasks.StopExecution(execution).ThrowIfError();
        TaskSnapshot paused = environment.Wait(id, snapshot =>
            snapshot.State == TaskState.Paused
            && snapshot.Executions
                .All(entry => entry.State == ExecutionState.Interrupted));

        var task = environment.Registry.Find(id).ThrowIfError();
        Kernel.Execution.Contract.State.ExecutionSnapshot stopped = task.Executions.Single(candidate => candidate.Id == execution).Snapshot();
        Assert.Equal(ExecutionState.Interrupted, stopped.State);
        Assert.NotNull(stopped.RestoreData);
        Assert.True(Assert.Single(paused.View.Steps, step => step.State == FlowItemState.Blocked).CanRestore);

        environment.Runner.Gate.ClearHolds();
        environment.Runner.RestoreData = null;
        environment.Tasks.ResumeTask(id).ThrowIfError();
        environment.Wait(id, snapshot => snapshot.State == TaskState.Done);
    }

    [Fact(DisplayName = "排队执行在暂停恢复后重新启动")]
    public void AQueuedExecutionRestartsAfterPauseAndResume()
    {
        using TestEnvironment environment = TestEnvironment.Create(TestFlows.ManyRootsFlow);
        environment.Runner.RestoreData = new Kernel.Execution.Contract.Restore.ExecutionRestoreState("test", "state");
        environment.Runner.Gate.HoldAll();

        TaskId id = environment.Submit("目标");
        TaskSnapshot running = environment.Wait(
            id,
            snapshot => snapshot.View.Steps.Sum(step => step.Executions.Count) == 5);
        Assert.True(
            SpinWait.SpinUntil(() => environment.Runner.Started.Count == 4, TimeSpan.FromSeconds(5)),
            $"已启动执行 {environment.Runner.Started.Count} 个。");
        Assert.Equal(5, running.LiveExecutions);

        environment.Tasks.Pause(id).ThrowIfError();
        environment.Wait(id, snapshot => snapshot.State == TaskState.Paused && snapshot.LiveExecutions == 0);
        environment.Runner.Gate.ClearHolds();
        environment.Tasks.ResumeTask(id).ThrowIfError();
        TaskSnapshot done = environment.Wait(id, snapshot => snapshot.State == TaskState.Done);

        Assert.DoesNotContain(done.View.Steps, step => step.State == FlowItemState.Blocked);
        Assert.All(done.View.Steps, step =>
        {
            Assert.Equal(2, step.ExecutionCount);
            Assert.Equal(2, step.Executions.Count);
            Assert.Single(
                step.Executions,
                execution => execution.State == ExecutionState.Succeeded);
        });
    }

    [Fact(DisplayName = "已消耗请求的失败恢复仍从来源数据重试")]
    public void AFailedRestoreThatConsumedRequestsRetriesFromTheSourceData()
    {
        using TestEnvironment environment = TestEnvironment.Create(TestFlows.PortFlow);
        environment.Runner.RestoreData = new Kernel.Execution.Contract.Restore.ExecutionRestoreState("test", "state");
        environment.Runner.FailsWhen = _ => true;

        TaskId id = environment.Submit("目标");
        Assert.Equal(TaskState.Paused, environment.Wait(id, snapshot => snapshot.State == TaskState.Paused).State);

        environment.Runner.RestoreData = null;
        environment.Runner.Usage = new Kernel.Execution.Contract.Usage.ExecutionUsage(
            1,
            0,
            Kernel.Execution.Contract.Usage.TokenUsage.None);
        environment.Tasks.ResumeTask(id).ThrowIfError();
        TaskSnapshot paused = environment.Wait(id, snapshot =>
            snapshot.State == TaskState.Paused
            && snapshot.LiveExecutions == 0
            && snapshot.Executions.Count == 2);

        WorkTask task = environment.Registry.Find(id).ThrowIfError();
        Kernel.Execution.Contract.State.ExecutionSnapshot second = task.Executions[^1].Snapshot();
        Assert.NotNull(second.ContinuedFrom);
        Assert.Null(second.RestoreData);
        Assert.True(Assert.Single(paused.View.Steps, step => step.State == FlowItemState.Blocked).CanRestore);

        environment.Runner.FailsWhen = null;
        environment.Runner.Usage = new Kernel.Execution.Contract.Usage.ExecutionUsage(
            0,
            0,
            Kernel.Execution.Contract.Usage.TokenUsage.None);
        environment.Tasks.ResumeTask(id).ThrowIfError();
        TaskSnapshot done = environment.Wait(id, snapshot => snapshot.State == TaskState.Done);

        Assert.Equal(TaskState.Done, done.State);
        Assert.Equal(3, environment.Runner.Started.Count(execution => execution.Input.Node.Label.Value == "分析"));
        Assert.NotNull(environment.Runner.Starts[2]);
    }

    [Fact(DisplayName = "待处理目标与恢复并存并在恢复后保留")]
    public void APendingTargetSurvivesResumeAlongsideARestore()
    {
        using TestEnvironment environment = TestEnvironment.Create(TestFlows.ParallelRootFlow);
        environment.Runner.RestoreData = new Kernel.Execution.Contract.Restore.ExecutionRestoreState("test", "state");
        environment.Runner.FailsWhen = execution => execution.Input.Node.Label.Value == "先失败";
        environment.Runner.Gate.Hold(NodePath.Of("后完成"));

        TaskId id = environment.Submit("目标");
        Assert.Equal(TaskState.Paused, environment.Wait(id, snapshot => snapshot.State == TaskState.Paused).State);
        environment.Runner.Gate.Open(NodePath.Of("后完成"));
        environment.Wait(id, snapshot => snapshot.View.Steps.Any(
            step => step.Label == "后完成" && step.State == FlowItemState.Done));

        environment.Runner.FailsWhen = null;
        environment.Tasks.ResumeTask(id).ThrowIfError();
        environment.Wait(id, snapshot => snapshot.State == TaskState.Done);

        Assert.Contains(environment.Runner.Started, execution => execution.Input.Node.Label.Value == "下游");
    }

    [Fact(DisplayName = "终止运行中的恢复保留恢复数据")]
    public void TerminatingARunningRestoreKeepsRestoreData()
    {
        using TestEnvironment environment = TestEnvironment.Create(TestFlows.PortFlow);
        environment.Runner.RestoreData = new Kernel.Execution.Contract.Restore.ExecutionRestoreState("test", "state");
        environment.Runner.FailsWhen = _ => true;

        TaskId id = environment.Submit("目标");
        Assert.Equal(TaskState.Paused, environment.Settle(id).State);

        environment.Runner.FailsWhen = null;
        environment.Runner.Gate.HoldAll();
        environment.Tasks.ResumeTask(id).ThrowIfError();
        environment.Wait(id, snapshot => snapshot.Executions.Any(
            entry => entry.State == ExecutionState.Running));
        ExecutionId running = environment
            .Snapshot(id)
            .Executions
            .Last(entry => entry.State == ExecutionState.Running)
            .Id;

        environment.Tasks.StopTask(id).ThrowIfError();
        TaskSnapshot terminated = environment.Wait(id, snapshot =>
            snapshot.State == TaskState.Terminated
            && snapshot.Executions
                .All(entry => entry.State != ExecutionState.Running));

        var task = environment.Registry.Find(id).ThrowIfError();
        Assert.Contains(task.Executions, execution => execution.Snapshot().RestoreData is not null);
        Kernel.Execution.Contract.State.ExecutionSnapshot terminatedExecution = task
            .Executions
            .Single(execution => execution.Id == running)
            .Snapshot();
        Assert.Equal(ExecutionState.Interrupted, terminatedExecution.State);
        Assert.NotNull(terminatedExecution.RestoreData);
        Assert.DoesNotContain(terminated.View.Steps, step => step.State == FlowItemState.Blocked);
        environment.Tasks.ResumeTask(id).AssertErrorCode(FlowErrorCodes.TaskTerminated);

        environment.Runner.Gate.ClearHolds();
    }

    [Fact(DisplayName = "恢复准备对快照与派发只运行一次")]
    public void RestorePreparationRunsOnceForSnapshotsAndDispatch()
    {
        using TestEnvironment environment = TestEnvironment.Create(TestFlows.PortFlow);
        environment.Runner.RestoreData = new Kernel.Execution.Contract.Restore.ExecutionRestoreState("test", "state");
        environment.Runner.FailsWhen = _ => true;

        TaskId id = environment.Submit("目标");
        Assert.Equal(TaskState.Paused, environment.Settle(id).State);
        Assert.Equal(1, environment.Runner.PrepareCount);

        for (int i = 0; i < 3; i++)
        {
            Assert.True(Assert.Single(
                environment.Snapshot(id).View.Steps,
                step => step.State == FlowItemState.Blocked).CanRestore);
        }

        Assert.Equal(1, environment.Runner.PrepareCount);

        environment.Runner.FailsWhen = null;
        environment.Tasks.ResumeTask(id).ThrowIfError();
        environment.Wait(id, snapshot => snapshot.State == TaskState.Done);

        Assert.Equal(1, environment.Runner.PrepareCount);
    }

    [Fact(DisplayName = "恢复继承已提交端口")]
    public void RestoreInheritsSubmittedPorts()
    {
        using TestEnvironment environment = TestEnvironment.Create(TestFlows.PortFlow);
        environment.Runner.RestoreData = new Kernel.Execution.Contract.Restore.ExecutionRestoreState("test", "state");
        environment.Runner.FailsWhen = _ => true;

        TaskId id = environment.Submit("目标");
        Assert.Equal(TaskState.Paused, environment.Settle(id).State);

        environment.Runner.FailsWhen = null;
        environment.Runner.SubmitsPorts = false;
        environment.Tasks.ResumeTask(id).ThrowIfError();
        TaskSnapshot done = environment.Wait(id, snapshot => snapshot.State == TaskState.Done);

        Assert.Equal(TaskState.Done, done.State);
        WorkTask task = environment.Registry.Find(id).ThrowIfError();
        Assert.True(task.Executions.Count >= 2, $"执行次数为 {task.Executions.Count}。");
        Assert.Equal(task.Executions[0].Id, task.Executions[1].Snapshot().ContinuedFrom);
    }

    [Fact(DisplayName = "执行被保持时恢复不再次暂停")]
    public void ResumeDuringAHeldExecutionDoesNotPauseAgain()
    {
        using TestEnvironment environment = TestEnvironment.Create(TestFlows.PortFlow);
        environment.Runner.RestoreData = new Kernel.Execution.Contract.Restore.ExecutionRestoreState("test", "state");
        environment.Runner.FailsWhen = _ => true;
        environment.Runner.Gate.HoldAll();
        environment.Runner.IgnoreCancellationWhileHeld = true;

        TaskId id = environment.Submit("目标");
        environment.Wait(id, snapshot => snapshot.LiveExecutions > 0);
        ExecutionId first = environment.Registry.LiveExecutions().Single().Id;

        environment.Tasks.Pause(id).ThrowIfError();
        environment.Tasks.ResumeTask(id).ThrowIfError();
        environment.Runner.IgnoreCancellationWhileHeld = false;
        environment.Runner.FailsWhen = execution => execution.Id.Value == first.Value;

        environment.Runner.Gate.ClearHolds();
        TaskSnapshot done = environment.Wait(id, snapshot => snapshot.State == TaskState.Done);

        Assert.Equal(TaskState.Done, done.State);
        Assert.True(environment.Registry.Find(id).ThrowIfError().Executions.Count >= 2, $"执行次数为 {environment.Registry.Find(id).ThrowIfError().Executions.Count}。");
    }
}