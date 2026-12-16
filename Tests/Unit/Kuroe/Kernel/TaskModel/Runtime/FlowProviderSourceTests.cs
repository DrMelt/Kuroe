using ErrorOr;
using Kuroe.Kernel.Control.Contract;
using Kuroe.CodeFlow.Record.Contract;
using Kuroe.Kernel.Presentation.Contract;
using Kuroe.Kernel.Control.Runtime;
using Kuroe.Kernel.TaskModel.Runtime.Persistence;
using Kuroe.Kernel.TaskModel.Presentation.Contract;
using Kuroe.Kernel.TaskModel.Record.Contract;
using Kuroe.Kernel.TaskModel.Contract;
using Kuroe.TestSupport;
using Xunit;

namespace Kuroe.Kernel.TaskModel.Runtime.Tests;

/// <summary>流程实现分派：恢复按存档定义选择实现，同一种类可以有多个实现。</summary>
public sealed class FlowProviderSourceTests
{
    /// <summary>测试用的执行核，派发器不启动后台任务。</summary>
    private static Execution.ExecutionRuntime Runtime() =>
        new(new Execution.ExecutionDispatcher(), TestTime.Clock());
    [Fact(DisplayName = "身份按实现查找提供方")]
    public void IdentityFindsProviderByImplementation()
    {
        FlowProvider first = Provider("first");
        FlowProvider second = Provider("second");
        FlowProviderSource source = new([first, second]);

        ErrorOr<FlowProvider> found = source.Find(CodeRecord("second").Identity);

        Assert.False(found.IsError);
        Assert.Same(second, found.Value);
    }

    [Fact(DisplayName = "未知实现返回错误")]
    public void UnknownImplementationReturnsAnError()
    {
        FlowProviderSource source = new([Provider("first")]);

        ErrorOr<FlowProvider> found = source.Find(CodeRecord("missing").Identity);

        found.AssertErrorCode(FlowErrorCodes.RecordFormat);
    }

    [Fact(DisplayName = "同一身份的多个提供方被拒绝")]
    public void SeveralProvidersForTheSameIdentityAreRejected()
    {
        FlowProviderSource source = new([Provider("same"), Provider("same")]);

        ErrorOr<FlowProvider> found = source.Find(CodeRecord("same").Identity);

        found.AssertErrorCode(FlowErrorCodes.RecordFormat);
    }

    [Fact(DisplayName = "名称解析到拥有它的提供方")]
    public void NameResolvesTheProviderThatOwnsIt()
    {
        FlowProvider first = Provider("first");
        FlowProvider second = Provider("second");
        FlowProviderSource source = new([first, second]);

        ErrorOr<FlowProvider> found = source.Resolve(new FlowName("second"));

        Assert.Same(second, found.Value);
    }

    [Fact(DisplayName = "同名多实现按实现解析")]
    public void SameNameResolvesTheSelectedImplementation()
    {
        FlowProvider first = Provider("共享", "graph");
        FlowProvider second = Provider("共享", "maf");
        FlowProviderSource source = new([first, second]);

        source.Resolve(new FlowName("共享")).AssertErrorCode(FlowErrorCodes.FlowName);
        Assert.Same(second, source.Resolve(new FlowName("共享"), new FlowImplementation("maf")).Value);
        Assert.Equal(2, source.FindAll(new FlowName("共享")).Count);
    }

    [Fact(DisplayName = "恢复使用身份选中的提供方")]
    public void RestoreUsesTheProviderSelectedByTheIdentity()
    {
        FlowProvider first = Provider("first");
        FlowProvider second = Provider("second");
        ExecutionIndex executions = new();
        TaskRegistry registry = new(executions);
        TaskRestoreRuntime runtime = new(
            registry,
            Runtime(),
            new FlowProviderSource([first, second]),
            new UnusedRuntime(),
            TestTime.Clock());

        TaskSnapshot snapshot = runtime.Restore(CodeTask("second")).ThrowIfError();

        Assert.Equal("second", snapshot.View.Name);
    }

    private static FlowProvider Provider(string implementation) =>
        Provider(implementation, implementation);

    private static FlowProvider Provider(string name, string implementation)
    {
        TestIdentity identity = new(name, implementation);
        return new FlowProvider(
            identity,
            new TestSubmission(),
            null,
            new TestControls(),
            new TestPresentation(implementation),
            new TestRecords());
    }

    private static FlowRecord CodeRecord(string implementation) =>
        new(
            new FlowIdentity(new FlowName(implementation), CodeFlowKind.Value, implementation),
            new CodeFlowDefinitionRecord(implementation, new Dictionary<string, string>()),
            new CodeFlowStateRecord(
                new StartInputs([]),
                FlowTexts.Empty,
                new Dictionary<string, string>()));

    private static TaskRecord CodeTask(string implementation)
    {
        DateTimeOffset at = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
        return new TaskRecord(
            new TaskIdentity(new TaskId(11), "代码任务", at, at),
            at,
            TaskLifecycle.Active,
            Completed: false,
            [],
            CodeRecord(implementation),
            []);
    }

    private sealed class TestIdentity(string flowName, string implementation) : IFlowIdentity
    {
        public string DisplayName => implementation;

        public string Implementation => implementation;

        public bool Claims(FlowName name) => name.Value == flowName;

        public bool Claims(FlowIdentity identity) =>
            identity.Kind == CodeFlowKind.Value
            && identity.Implementation == implementation;
    }

    private sealed class TestSubmission : IFlowSubmission
    {
        public ErrorOr<FlowSubmission> Prepare(TaskId id, FlowName name, StartInputs inputs, string? title) =>
            throw new NotSupportedException();

        public ErrorOr<FlowRestore> Restore(TaskRecord record) =>
            new FlowRestore(
                new TestState(record.Flow.State is CodeFlowStateRecord state ? state.Inputs : new StartInputs([])),
                FlowTexts.Empty,
                [],
                FlowSeed.Empty);
    }

    private sealed class TestState(StartInputs inputs) : IFlowState
    {
        public StartInputs Inputs { get; } = inputs;
    }

    private sealed class TestControls : IFlowControlFactory
    {
        public IFlowControl CreateControl(ITaskFlowContext task) => throw new NotSupportedException();
    }

    private sealed class TestPresentation(string name) : IFlowPresentation
    {
        public IFlowView CaptureView(ITaskFlowView task) =>
            new FlowView(name, "code", null, [], [], [], new FlowImplementation("code"), FlowPageShapes.Block, []);

    }

    private sealed class TestRecords : IFlowRecordSource
    {
        public FlowRecord CaptureRecord(ITaskFlowContext task) => throw new NotSupportedException();
    }

    private sealed class UnusedRuntime : IFlowRuntime
    {
        public void Start(ITaskFlowHost task) => throw new NotSupportedException();

        public void Restore(ITaskFlowHost task, FlowSeed seed)
        {
        }

        public void Pause(ITaskFlowContext task) => throw new NotSupportedException();

        public ErrorOr<Success> StopExecution(ITaskFlowContext task, Execution.Contract.Identity.ExecutionId id) =>
            throw new NotSupportedException();

        public void ResumeTask(ITaskFlowContext task, bool continueRestores = true) =>
            throw new NotSupportedException();

        public int Rerun(ITaskFlowContext task) => throw new NotSupportedException();

        public ErrorOr<Success> Terminate(ITaskFlowContext task) => throw new NotSupportedException();

        public Task ShutdownAsync() => Task.CompletedTask;
    }
}