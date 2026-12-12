using ErrorOr;
using Kuroe.Kernel.Control.Shared;
using Kuroe.Kernel.Execution.Shared.Identity;
using Kuroe.Kernel.Execution.Shared.Runtime;
using Kuroe.Kernel.Input.Shared;
using Kuroe.Kernel.Presentation.Shared;
using Kuroe.Kernel.Control.Runtime;
using Kuroe.Kernel.Tasks.Presentation.Shared;
using Kuroe.Kernel.Tasks.Records.Shared;
using Kuroe.Kernel.Tasks.Shared;
using Xunit;

namespace Kuroe.Kernel.Tasks.Runtime.Tests;

/// <summary>任务控制状态：瞬态 Done 快照不阻止暂停与终止，真正完成后才拒绝。</summary>
public sealed class WorkTaskTests
{
    /// <summary>测试用的执行核，派发器不启动后台任务。</summary>
    private static Execution.ExecutionRuntime Runtime() =>
        new(new Execution.ExecutionDispatcher(), TimeProvider.System);
    [Fact(DisplayName = "暂停接受瞬时完成快照")]
    public void Pause_accepts_transient_done_snapshot()
    {
        WorkTask task = CreateTask();

        Assert.Equal(TaskState.Done, task.State);
        Assert.False(task.Completed);

        ErrorOr<Success> paused = task.UnderLock(task.Pause);

        Assert.False(paused.IsError);
        Assert.Equal(TaskState.Paused, task.State);
        Assert.False(task.Completed);
    }

    [Fact(DisplayName = "终止接受瞬时完成快照")]
    public void Terminate_accepts_transient_done_snapshot()
    {
        WorkTask task = CreateTask();

        Assert.Equal(TaskState.Done, task.State);
        Assert.False(task.Completed);

        ErrorOr<Success> terminated = task.UnderLock(task.Terminate);

        Assert.False(terminated.IsError);
        Assert.Equal(TaskState.Terminated, task.State);
        Assert.False(task.Completed);
    }

    [Fact(DisplayName = "暂停拒绝已完成任务")]
    public void Pause_rejects_completed_task()
    {
        WorkTask task = CreateTask();
        MarkCompleted(task);

        ErrorOr<Success> paused = task.UnderLock(task.Pause);

        Assert.True(paused.IsError);
        Assert.Equal(FlowErrorCodes.TaskDoneCannotPause, paused.FirstError.Code);
    }

    [Fact(DisplayName = "终止拒绝已完成任务")]
    public void Terminate_rejects_completed_task()
    {
        WorkTask task = CreateTask();
        MarkCompleted(task);

        ErrorOr<Success> terminated = task.UnderLock(task.Terminate);

        Assert.True(terminated.IsError);
        Assert.Equal(FlowErrorCodes.TaskDoneCannotTerminate, terminated.FirstError.Code);
    }

    [Fact(DisplayName = "构造只绑定一次状态")]
    public void Construction_binds_state_once()
    {
        StartInputs inputs = StartInputs.Single(new PortName("目标"), "目标");
        TestProvider provider = new();

        _ = new WorkTask(
            new TaskRegistry(new ExecutionIndex()),
            Runtime(),
            new TaskId(1),
            inputs,
            FlowTexts.Empty,
            "测试任务",
            provider.Provider,
            new TestState(inputs),
            null,
            time: TimeProvider.System);

        Assert.Equal(1, provider.Binder.Binds);
    }

    [Fact(DisplayName = "清理已收口移除输入注册")]
    public void ClearSettled_removes_input_registration()
    {
        FakeInputDelivery inputs = new([]);
        TaskRegistry registry = new(new ExecutionIndex(), inputs);
        WorkTask task = CreateTask(registry);
        registry.Adopt(task);

        IReadOnlyList<TaskId> cleared = registry.ClearSettled();

        Assert.Equal([task.Id], cleared);
        Assert.Equal([task.Id], inputs.Removed);
    }

    [Fact(DisplayName = "快照装配任务与表现的公共字段")]
    public void Snapshot_assembles_common_fields_from_task_and_presentation()
    {
        FlowPendingStep pending = new(FlowStepPath.Of("等待"), FlowPendingKind.Approve, "确认");
        FakeInputDelivery inputs = new([pending]);
        WorkTask task = CreateTask(new TaskRegistry(new ExecutionIndex(), inputs));
        IFlowView view = new FlowView("测试", "test", null, [], [], [], new FlowImplementation("test"), FlowPageShapes.Block, []);
        FlowTexts startTexts = new(new Dictionary<PortName, string> { [new PortName("目标")] = "目标" });

        TaskSnapshot snapshot = TaskSnapshotFactory.Create(task, view, startTexts);

        Assert.Multiple(
            () => Assert.Equal(task.Id, snapshot.Id),
            () => Assert.Equal(task.Title, snapshot.Title),
            () => Assert.Equal(task.Inputs, snapshot.Inputs),
            () => Assert.Same(view, snapshot.View),
            () => Assert.Equal(task.State, snapshot.State),
            () => Assert.Equal(task.RecordEntries, snapshot.RecordEntries),
            () => Assert.Equal(task.CreatedAt, snapshot.CreatedAt),
            () => Assert.Equal(task.LastActivityAt, snapshot.LastActivityAt),
            () => Assert.Same(startTexts, snapshot.StartTexts));

        PendingStepView step = Assert.Single(snapshot.Pending);
        Assert.Multiple(
            () => Assert.Equal("等待", step.Path),
            () => Assert.Equal(PendingStepKind.Approve, step.Kind),
            () => Assert.Equal("确认", step.Question));
    }

    [Fact(DisplayName = "执行记录写入任务记录并通知任务变化")]
    public void Execution_record_writes_into_task_record_and_notifies_change()
    {
        TaskRegistry registry = new(new ExecutionIndex());
        WorkTask task = CreateTask(registry);
        int changed = 0;
        registry.Changed += id =>
        {
            if (id == task.Id)
            {
                changed++;
            }
        };
        IProcessRecordWriter writer = task.CreateRecordWriter(new ExecutionId(7));
        List<string> published = [];
        registry.RecordChanged += change =>
        {
            if (change.Task == task.Id)
            {
                published.Add(change.Entry.Label);
            }
        };

        writer.AppendRecord("输入", "问题");
        writer.AppendEntry("工具", "调用");

        Assert.Equal(2, changed);
        Assert.Equal(["工具"], published);
        Assert.Equal("输入", task.RecordEntries[^2].Label);
        Assert.Equal("工具", task.RecordEntries[^1].Label);
        Assert.True(task.RecordEntries[^2].Execution == new ExecutionId(7));
        Assert.True(task.RecordEntries[^1].Execution == new ExecutionId(7));
    }

    [Fact(DisplayName = "连续记录写入每次都通知任务变化")]
    public void Consecutive_record_writes_each_notify_change()
    {
        TaskRegistry registry = new(new ExecutionIndex());
        WorkTask task = CreateTask(registry);
        int changed = 0;
        registry.Changed += id =>
        {
            if (id == task.Id)
            {
                changed++;
            }
        };
        IProcessRecordWriter writer = task.CreateRecordWriter(new ExecutionId(7));

        writer.AppendRecord("输入", "一");
        writer.AppendRecord("输入", "二");

        Assert.Equal(2, changed);
        Assert.Equal(2, task.RecordEntries.Count);
    }

    [Fact(DisplayName = "并行执行的流式增量按执行合并")]
    public void Streaming_deltas_merge_by_execution()
    {
        WorkTask task = CreateTask();
        IProcessRecordWriter first = task.CreateRecordWriter(new ExecutionId(7));
        IProcessRecordWriter second = task.CreateRecordWriter(new ExecutionId(8));

        first.AppendContent("test.reply.v1", "回复", "甲一");
        second.AppendContent("test.reply.v1", "回复", "乙一");
        first.AppendContent("test.reply.v1", "回复", "甲二");
        second.AppendContent("test.reply.v1", "回复", "乙二");

        Assert.Equal(2, task.RecordEntries.Count);
        Assert.Equal("甲一甲二", task.RecordEntries[0].Text);
        Assert.Equal("乙一乙二", task.RecordEntries[1].Text);
    }

    [Fact(DisplayName = "任务时间戳跟随注入时钟")]
    public void Task_timestamps_follow_the_injected_clock()
    {
        StubTimeProvider time = new(TestTime.At);
        StartInputs inputs = StartInputs.Single(new PortName("目标"), "目标");
        WorkTask task = new(
            new TaskRegistry(new ExecutionIndex()),
            Runtime(),
            new TaskId(1),
            inputs,
            FlowTexts.Empty,
            "测试任务",
            new TestProvider().Provider,
            new TestState(inputs),
            null,
            time: time);

        Assert.Equal(TestTime.At, task.CreatedAt);
        Assert.Equal(TestTime.At, task.LastActivityAt);

        DateTimeOffset later = TestTime.At.AddMinutes(5);
        time.Set(later);
        ErrorOr<Success> paused = task.UnderLock(task.Pause);

        Assert.False(paused.IsError);
        Assert.Equal(later, task.LastActivityAt);
        Assert.Equal(later, task.RecordEntries[^1].At);
    }

    private static WorkTask CreateTask(TaskRegistry? registry = null)
    {
        StartInputs inputs = StartInputs.Single(new PortName("目标"), "目标");
        TestProvider provider = new();

        return new WorkTask(
            registry ?? new TaskRegistry(new ExecutionIndex()),
            Runtime(),
            new TaskId(1),
            inputs,
            FlowTexts.Empty,
            "测试任务",
            provider.Provider,
            new TestState(inputs),
            null,
            time: TimeProvider.System);
    }

    private static void MarkCompleted(WorkTask task) =>
        task.UnderLock(() =>
        {
            ((ITaskFlowContext)task).MarkCompleted();
            return true;
        });

    private sealed class TestState(StartInputs inputs) : IFlowState
    {
        public StartInputs Inputs { get; } = inputs;
    }

    private sealed class TestProvider
    {
        public TestProvider()
        {
            Identity = new TestIdentity();
            Presentation = new TestPresentation();
            Binder = new TestBinder();
            Provider = new FlowProvider(
                Identity,
                new TestSubmission(),
                Binder,
                new TestControls(),
                Presentation,
                new TestRecords());
        }

        public IFlowIdentity Identity { get; }

        public IFlowPresentation Presentation { get; }

        public TestBinder Binder { get; }

        public FlowProvider Provider { get; }
    }

    private sealed class TestIdentity : IFlowIdentity
    {
        public string DisplayName => "测试";

        public string Implementation => "test";

        public bool Handles(FlowName name) => false;

        public bool Handles(FlowIdentity identity) => false;
    }

    private sealed class TestSubmission : IFlowSubmission
    {
        public ErrorOr<FlowSubmission> Prepare(TaskId id, FlowName name, StartInputs inputs, string? title) =>
            throw new NotSupportedException();

        public ErrorOr<FlowRestore> Restore(TaskRecord record) => throw new NotSupportedException();
    }

    private sealed class TestBinder : IFlowStateBinder
    {
        public int Binds { get; private set; }

        public void Bind(ITaskFlowContext task) => Binds++;
    }

    private sealed class TestControls : IFlowControlFactory
    {
        public IFlowControl CreateControl(ITaskFlowContext task) => throw new NotSupportedException();
    }

    private sealed class TestPresentation : IFlowPresentation
    {
        public IFlowView CaptureView(ITaskFlowView task) =>
            new FlowView("测试", "test", null, [], [], [], new FlowImplementation("test"), FlowPageShapes.Block, []);
    }

    private sealed class TestRecords : IFlowRecordSource
    {
        public FlowRecord CaptureRecord(ITaskFlowContext task) => throw new NotSupportedException();
    }

    private sealed class FakeInputDelivery(IReadOnlyList<FlowPendingStep> pending) : IInputDelivery
    {
        public List<TaskId> Removed { get; } = [];

        public IReadOnlyList<FlowPendingStep> Pending(TaskId task) => pending;

        public ErrorOr<Success> Deliver(TaskId task, FlowStepPath step, string input) => Result.Success;

        public void Remove(TaskId task) => Removed.Add(task);
    }
}