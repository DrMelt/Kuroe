using ErrorOr;
using Kuroe.Kernel.Control.Contract;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.Runtime;
using Kuroe.Kernel.Input.Contract;
using Kuroe.Kernel.Presentation.Contract;
using Kuroe.Kernel.Control.Runtime;
using Kuroe.Kernel.TaskModel.Presentation.Contract;
using Kuroe.Kernel.TaskModel.Record.Contract;
using Kuroe.Kernel.TaskModel.Contract;
using Xunit;

namespace Kuroe.Kernel.TaskModel.Runtime.Tests;

/// <summary>任务控制状态：瞬态 Done 快照不阻止暂停与终止，真正完成后才拒绝。</summary>
public sealed class WorkTaskTests
{
    /// <summary>测试用的执行核，派发器不启动后台任务。</summary>
    private static Execution.ExecutionRuntime Runtime() =>
        new(new Execution.ExecutionDispatcher(), TestTime.Clock());
    [Fact(DisplayName = "暂停接受瞬时完成快照")]
    public void PauseAcceptsTransientDoneSnapshot()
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
    public void TerminateAcceptsTransientDoneSnapshot()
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
    public void PauseRejectsCompletedTask()
    {
        WorkTask task = CreateTask();
        MarkCompleted(task);

        ErrorOr<Success> paused = task.UnderLock(task.Pause);

        paused.AssertErrorCode(FlowErrorCodes.TaskDoneCannotPause);
    }

    [Fact(DisplayName = "终止拒绝已完成任务")]
    public void TerminateRejectsCompletedTask()
    {
        WorkTask task = CreateTask();
        MarkCompleted(task);

        ErrorOr<Success> terminated = task.UnderLock(task.Terminate);

        terminated.AssertErrorCode(FlowErrorCodes.TaskDoneCannotTerminate);
    }

    [Fact(DisplayName = "构造只绑定一次状态")]
    public void ConstructionBindsStateOnce()
    {
        StartInputs inputs = new(new PortName("目标"), "目标");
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
            time: TestTime.Clock());

        Assert.Equal(1, provider.Binder.Binds);
    }

    [Fact(DisplayName = "清理已收口移除输入注册")]
    public void ClearSettledRemovesInputRegistration()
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
    public void SnapshotAssemblesCommonFieldsFromTaskAndPresentation()
    {
        FlowPendingStep pending = new(FlowStepPath.Of("等待"), FlowPendingKind.Approve, "确认");
        FakeInputDelivery inputs = new([pending]);
        WorkTask task = CreateTask(new TaskRegistry(new ExecutionIndex(), inputs));
        IFlowView view = new FlowView("测试", "test", null, [], [], [], new FlowImplementation("test"));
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
    public void ExecutionRecordWritesIntoTaskRecordAndNotifiesChange()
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
    public void ConsecutiveRecordWritesEachNotifyChange()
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
    public void StreamingDeltasMergeByExecution()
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
    public void TaskTimestampsFollowTheInjectedClock()
    {
        StubTimeProvider time = new(TestTime.At);
        StartInputs inputs = new(new PortName("目标"), "目标");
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

    [Fact(DisplayName = "任务概要不生成执行与过程记录并带上流程名与待处理数")]
    public void SummaryCarriesListFieldsWithoutExecutionsOrRecords()
    {
        FlowPendingStep pending = new(FlowStepPath.Of("等待"), FlowPendingKind.Input, "要什么");
        TaskRegistry registry = new(new ExecutionIndex(), new FakeInputDelivery([pending]));
        WorkTask task = CreateTask(registry);

        TaskSummary summary = task.Summary();

        Assert.Equal(task.Id, summary.Id);
        Assert.Equal("测试任务", summary.Title);
        Assert.Equal("测试", summary.FlowName);
        Assert.Equal(task.State, summary.State);
        Assert.Equal(0, summary.LiveExecutions);
        Assert.Equal(0, summary.ProgressSteps);
        Assert.Equal(0, summary.TotalSteps);
        Assert.Equal(1, summary.PendingCount);
        Assert.Equal(task.CreatedAt, summary.CreatedAt);
        Assert.Equal(task.LastActivityAt, summary.LastActivityAt);
    }

    [Fact(DisplayName = "任务概要按创建时间与任务号排序")]
    public void RegistrySummariesAreOrderedByCreationThenId()
    {
        TaskRegistry registry = new(new ExecutionIndex());
        WorkTask later = new(
            registry,
            Runtime(),
            new TaskId(2),
            new StartInputs(new PortName("目标"), "目标"),
            FlowTexts.Empty,
            "后建",
            new TestProvider().Provider,
            new TestState(new StartInputs(new PortName("目标"), "目标")),
            null,
            time: new StubTimeProvider(TestTime.At));
        WorkTask earlier = new(
            registry,
            Runtime(),
            new TaskId(1),
            new StartInputs(new PortName("目标"), "目标"),
            FlowTexts.Empty,
            "先建",
            new TestProvider().Provider,
            new TestState(new StartInputs(new PortName("目标"), "目标")),
            null,
            time: new StubTimeProvider(TestTime.At.AddMinutes(-1)));
        registry.Adopt(later);
        registry.Adopt(earlier);

        IReadOnlyList<TaskSummary> summaries = registry.Summaries();

        Assert.Equal(
            [new TaskId(1), new TaskId(2)],
            summaries.Select(summary => summary.Id));
    }

    private static WorkTask CreateTask(TaskRegistry? registry = null)
    {
        StartInputs inputs = new(new PortName("目标"), "目标");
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
            time: TestTime.Clock());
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

        public bool Claims(FlowName name) => false;

        public bool Claims(FlowIdentity identity) => false;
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
            new FlowView("测试", "test", null, [], [], [], new FlowImplementation("test"));
    }

    private sealed class TestRecords : IFlowRecordSource
    {
        public FlowRecord CaptureRecord(ITaskFlowContext task) => throw new NotSupportedException();
    }

    private sealed class FakeInputDelivery(IReadOnlyList<FlowPendingStep> pending) : IInputDelivery
    {
        public List<TaskId> Removed { get; } = [];

        public IReadOnlyList<FlowPendingStep> Pending(TaskId task) => pending;

        public ErrorOr<Success> Deliver(TaskId task, FlowStepPath stepPath, string input) => Result.Success;

        public void Remove(TaskId task) => Removed.Add(task);
    }
}