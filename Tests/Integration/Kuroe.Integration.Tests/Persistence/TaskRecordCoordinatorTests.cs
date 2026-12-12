using ErrorOr;
using Kuroe.Flow.Records.Shared;
using Kuroe.Flow.Graph.Shared.Graph.Records;
using Kuroe.Kernel.Tasks.Persistence.Files.Shared;
using Kuroe.Kernel.Tasks.Persistence.Saving;
using Kuroe.Kernel.Tasks.Runtime.Persistence;
using Kuroe.Kernel.Tasks.Records.Shared;
using Kuroe.Flow.Graph.Shared.RuntimeGraph.Nodes;
using Kuroe.Kernel.Tasks.Shared;
using Kuroe.Flow.TestSupport;
using Xunit;

namespace Kuroe.Integration.Tests.Persistence;

/// <summary>存档协调：变更标记、自动写盘、刷新、删除与失败重试。</summary>
public sealed class TaskRecordCoordinatorTests : IDisposable
{
    private readonly TestEnvironment _environment = TestEnvironment.Create(persistTasks: true);
    private readonly RecordingTaskRecordStore _store = new();

    [Fact(DisplayName = "刷新写入有变更的任务")]
    public async Task Flush_writes_dirty_task()
    {
        TaskId id = _environment.Submit("写存档");
        TaskRecordCoordinator coordinator = CreateCoordinator();

        coordinator.MarkDirty(id);
        await coordinator.FlushAsync();

        TaskRecord record = Assert.Single(_store.ReadAll().Records);
        Assert.Equal(id, record.Identity.Id);
    }

    [Fact(DisplayName = "刷新单个任务写入其存档")]
    public async Task Flush_single_task_writes_it()
    {
        TaskId id = _environment.Submit("写单个任务");
        TaskRecordCoordinator coordinator = CreateCoordinator();

        await coordinator.FlushAsync(id);

        Assert.Equal(id, Assert.Single(_store.ReadAll().Records).Identity.Id);
    }

    [Fact(DisplayName = "任务变更时无需显式刷新即写入")]
    public async Task Change_writes_without_explicit_flush()
    {
        _ = CreateCoordinator();
        TaskId id = _environment.Submit("自动写盘");

        await _store.NextWrite(record => record.Identity.Id == id);

        Assert.Equal(id, Assert.Single(_store.ReadAll().Records).Identity.Id);
    }

    [Fact(DisplayName = "阻塞任务无需显式刷新即写入原因")]
    public async Task Blocked_task_writes_reason_without_explicit_flush()
    {
        _ = CreateCoordinator();
        _environment.Runner.SubmitsPorts = false;
        TaskId id = _environment.Submit("阻塞写盘");
        await _environment.WaitAsync(id, snapshot => snapshot.State == TaskState.Blocked);

        TaskRecordWrite write = await _store.NextWrite(saved =>
            saved.Identity.Id == id
            && State(saved).Nodes.OfType<ExecutableNodeRecord>().Any(node => node.Common.Block is not null));

        ExecutableNodeRecord blocked = Assert.Single(
            State(write.Record).Nodes.OfType<ExecutableNodeRecord>(),
            node => node.Common.Block is not null);
        NodeBlock block = Assert.IsType<NodeBlock>(blocked.Common.Block);
        Assert.Contains("执行输出不完整", block.Summary);
    }

    [Fact(DisplayName = "未标记变更的刷新不写入")]
    public async Task Flush_without_mark_writes_nothing()
    {
        TaskRecordCoordinator coordinator = CreateCoordinator();

        await coordinator.FlushAsync();

        Assert.Empty(_store.ReadAll().Records);
    }

    [Fact(DisplayName = "释放后不再写入")]
    public async Task Dispose_stops_writes()
    {
        TaskId id = _environment.Submit("释放后");
        TaskRecordCoordinator coordinator = CreateCoordinator();
        coordinator.Dispose();

        coordinator.MarkDirty(id);
        await coordinator.FlushAsync(id);

        Assert.Empty(_store.ReadAll().Records);
    }

    [Fact(DisplayName = "移除任务删除存档")]
    public void Remove_deletes_record()
    {
        TaskRecord record = TaskRecordFixture.Create();
        Assert.False(_store.Write(record).IsError);
        TaskRecordCoordinator coordinator = CreateCoordinator();

        ErrorOr<Success> removed = coordinator.Remove(record.Identity.Id);
        Assert.False(removed.IsError, removed.ErrorsText());

        Assert.Empty(_store.ReadAll().Records);
    }

    [Fact(DisplayName = "完成的任务写入终态存档")]
    public async Task Completed_task_writes_terminal_record()
    {
        _ = CreateCoordinator();
        TaskId id = _environment.Submit("完成写盘");

        await _environment.SettleAsync(id);
        TaskRecordWrite write = await _store.NextWrite(record => record.Identity.Id == id && record.Completed);

        Assert.True(write.Record.Completed);
    }

    [Fact(DisplayName = "写入失败时存档保留到下次刷新")]
    public async Task Write_failure_keeps_record_pending_until_next_flush()
    {
        TaskId id = _environment.Submit("失败重试");
        InMemoryTaskRecordStore inner = new();
        FailOnceStore store = new(inner);
        TaskRecordCoordinator coordinator = new(
            new TaskRecordSource(_environment.Registry),
            store,
            TimeSpan.FromMilliseconds(10));

        coordinator.MarkDirty(id);
        await store.Failed;

        await coordinator.FlushAsync();

        Assert.Equal(id, Assert.Single(inner.ReadAll().Records).Identity.Id);
    }

    [Fact(DisplayName = "写入期间发生的变更在同次刷新写入")]
    public async Task Change_during_write_is_written_in_the_same_flush()
    {
        TaskId id = _environment.Submit("写入期间变化");
        InMemoryTaskRecordStore inner = new();
        BlockingStore store = new(inner);
        TaskRecordCoordinator coordinator = new(
            new TaskRecordSource(_environment.Registry),
            store,
            TimeSpan.FromMilliseconds(10));

        coordinator.MarkDirty(id);
        await store.Entered;

        Assert.False(_environment.Tasks.Rename(id, "写入期间改名").IsError);
        store.Release();

        await coordinator.FlushAsync();

        TaskRecord record = Assert.Single(inner.ReadAll().Records);
        Assert.Equal("写入期间改名", record.Identity.Title);
    }

    private TaskRecordCoordinator CreateCoordinator() =>
        new(new TaskRecordSource(_environment.Registry), _store, TimeSpan.FromMilliseconds(10));

    private sealed class FailOnceStore(ITaskRecordStore inner) : ITaskRecordStore
    {
        private readonly TaskCompletionSource _failed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _pending = 1;

        /// <summary>第一次写入已尝试并失败。</summary>
        public Task Failed => _failed.Task;

        public TaskStoreReadResult ReadAll() => inner.ReadAll();

        public ErrorOr<Success> Write(TaskRecord record)
        {
            if (Interlocked.Exchange(ref _pending, 0) == 1)
            {
                _failed.TrySetResult();

                return [Error.Failure("Test.Write", "写入失败。")];
            }

            return inner.Write(record);
        }

        public ErrorOr<Success> Delete(TaskId id) => inner.Delete(id);
    }

    private sealed class BlockingStore(ITaskRecordStore inner) : ITaskRecordStore
    {
        private readonly TaskCompletionSource _entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _first = 1;

        /// <summary>第一次写入已进入并在此保持。</summary>
        public Task Entered => _entered.Task;

        /// <summary>放行第一次写入。</summary>
        public void Release() => _release.TrySetResult();

        public TaskStoreReadResult ReadAll() => inner.ReadAll();

        public ErrorOr<Success> Write(TaskRecord record)
        {
            if (Interlocked.Exchange(ref _first, 0) == 1)
            {
                _entered.TrySetResult();
                _release.Task.GetAwaiter().GetResult();
            }

            return inner.Write(record);
        }

        public ErrorOr<Success> Delete(TaskId id) => inner.Delete(id);
    }

    private static GraphFlowStateRecord State(TaskRecord record) =>
        Assert.IsType<GraphFlowStateRecord>(record.Flow.State);

    public void Dispose() => _environment.Dispose();
}
