using ErrorOr;
using Kuroe.Host.Composition.Configuration.FileSystem;
using Kuroe.Kernel.TaskModel.Persistence.FileSystem.Contract;
using Kuroe.Kernel.TaskModel.Contract;
using Xunit;

namespace Kuroe.Integration.Tests.Persistence;

/// <summary>任务租约随任务生命周期获取与释放：创建即持有，终止与清理后放开。租约走内存替身。</summary>
public sealed class TaskLeaseLifecycleTests : IDisposable
{
    private readonly TestEnvironment _environment = TestEnvironment.Create(TestFlows.InputFlow, persistTasks: true);

    [Fact(DisplayName = "提交后持有租约直到任务停止")]
    public void SubmitHoldsTheLeaseUntilTheTaskIsStopped()
    {
        ITaskLeaseStore probe = Probe();
        TaskId id = _environment.Submit("占用任务");

        ErrorOr<Success> held = probe.TryAcquire(id);

        held.AssertErrorCode(FlowErrorCodes.TaskLease);
        Assert.Equal(ErrorType.Conflict, held.FirstError.Type);

        _environment.Tasks.StopTask(id).ThrowIfError();

        probe.TryAcquire(id).ThrowIfError();
    }

    [Fact(DisplayName = "清理已收口任务释放租约")]
    public void ClearSettledReleasesTheLease()
    {
        ITaskLeaseStore probe = Probe();
        TaskId id = _environment.Submit("完成占用");
        _environment.Wait(id, _ => _environment.Awaiting(id));
        _environment.Pendings.Answer(id, null, "回答").ThrowIfError();
        _environment.Settle(id);

        probe.TryAcquire(id).AssertErrorCode(FlowErrorCodes.TaskLease);

        _environment.Tasks.ClearSettled().ThrowIfError();

        probe.TryAcquire(id).ThrowIfError();
    }

    [Fact(DisplayName = "关闭释放租约")]
    public async Task ShutdownReleasesTheLease()
    {
        ITaskLeaseStore probe = Probe();
        TaskId id = _environment.Submit("退出占用");

        probe.TryAcquire(id).AssertErrorCode(FlowErrorCodes.TaskLease);

        await _environment.Tasks.ShutdownAsync();

        probe.TryAcquire(id).ThrowIfError();
    }

    /// <summary>同一存档目录上的内存租约探针。</summary>
    private ITaskLeaseStore Probe() =>
        _environment.Leases.Create(KuroePaths.At(_environment.Root).RecordsDirectory);

    public void Dispose() => _environment.Dispose();
}
