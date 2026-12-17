using ErrorOr;
using Kuroe.Kernel.Control.Contract;
using Kuroe.Kernel.Execution;
using Kuroe.CodeFlow.Record.Contract;
using Kuroe.Kernel.TaskModel.Persistence.Serialization.Contract;
using Kuroe.Kernel.Presentation.Contract;
using Kuroe.Kernel.Control.Runtime;
using Kuroe.Kernel.TaskModel.Presentation.Contract;
using Kuroe.Kernel.TaskModel.Record.Contract;
using Kuroe.Kernel.TaskModel.Contract;
using Xunit;
using Kuroe.Kernel.Execution.Contract;
using Kuroe.Kernel.Execution.Contract.ErrorModel;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Report;
using Kuroe.Kernel.Execution.Contract.Request;
using Kuroe.Kernel.Execution.Contract.Runtime;
using Kuroe.Kernel.Execution.Contract.State;

namespace Kuroe.Kernel.TaskModel.Runtime.Tests;

/// <summary>代码定义流程使用执行端口与中性契约工具：输入、输出、状态读取、无法完成与存档往返。</summary>
public sealed class CodeFlowExecutionTests
{
    private static readonly ExecutionPortName Input = new("输入");
    private static readonly ExecutionPortName Conclusion = new("结论");
    private static readonly ExecutorIdentity Executor = new("code.test.runner");

    [Fact(DisplayName = "代码流程提交输出端口并读取其契约")]
    public async Task ACodeFlowSubmitsOutputPortsAndReadsItsContract()
    {
        Harness harness = Harness.Create();
        IExecution execution = harness.Open();

        await Harness.RunAsync(
            execution,
            new PortRunnerFactory(Conclusion, "得出结论"));

        Assert.Equal(ExecutionState.Succeeded, execution.State);

        ExecutionStatus status = ExecutionStatus.Of(execution.Request, execution.Snapshot().Outputs, execution.State);
        Assert.Empty(status.OutstandingOutputs);
        Assert.Equal("得出结论：目标", execution.Contract.Outputs![Conclusion].Text);

        TaskSnapshot snapshot = harness.Task.Snapshot();
        FlowStepView step = Assert.Single(snapshot.View.Steps);
        Assert.Contains(step.Outputs, port => port.Name == Conclusion.Value);
    }

    [Fact(DisplayName = "缺少运行器把执行标记为失败")]
    public async Task AMissingRunnerMarksTheExecutionFailed()
    {
        Harness harness = Harness.Create();
        IExecution execution = harness.Open();

        ErrorOr<Success> run = await Harness.RunAsync(execution, new ThrowingRunnerFactory());

        run.AssertErrorCode(ExecutionErrorCodes.Dispatch);
        Assert.Equal(ExecutionState.Failed, execution.State);
    }

    [Fact(DisplayName = "代码流程报告无法完成并保留原因")]
    public async Task ACodeFlowReportsCannotCompleteAndKeepsTheReason()
    {
        Harness harness = Harness.Create();
        IExecution execution = harness.Open();

        await Harness.RunAsync(execution, new CannotCompleteRunnerFactory());

        ExecutionStatus status = ExecutionStatus.Of(execution.Request, execution.Snapshot().Outputs, execution.State);
        Assert.Equal("缺少资料", status.CannotComplete?.Reason);
        Assert.Equal([Conclusion], status.OutstandingOutputs);
        Assert.Equal(ExecutionState.Failed, execution.State);
        Assert.Null(execution.Output);
        Assert.Contains(
            execution.Snapshot().Failures,
            failure => failure.Code == ExecutionErrorCodes.CannotComplete
                && failure.Message == "模型报告无法完成：缺少资料");
    }

    [Fact(DisplayName = "代码流程捕获并恢复自己的记录")]
    public void ACodeFlowCapturesAndRestoresItsOwnRecords()
    {
        Harness harness = Harness.Create();
        _ = harness.Open();

        TaskRecord record = harness.Task.CaptureRecord();
        TaskRecordSerializationMapper mapper = TaskRecordCodecs.Mapper();
        TaskRecord loaded = mapper.FromDocument(mapper.ToDocument(record).ThrowIfError()).ThrowIfError();

        CodeFlowDefinitionRecord definition = Assert.IsType<CodeFlowDefinitionRecord>(loaded.Flow.Definition);
        CodeFlowStateRecord state = Assert.IsType<CodeFlowStateRecord>(loaded.Flow.State);
        Assert.Equal(CodeIdentity.Id, definition.Implementation);
        Assert.Equal("test", definition.Values["mode"]);
        Assert.Equal("test", state.Values["mode"]);
        Assert.Equal("目标", state.Inputs.Text(new PortName("目标")));
        Assert.Equal("目标", loaded.Flow.Identity.Name.Value);
        Assert.Single(loaded.Executions);
    }

    private sealed class Harness
    {
        private Harness(WorkTask task, ExecutionIndex index, ExecutionRuntime runtime)
        {
            Task = task;
            Index = index;
            Runtime = runtime;
        }

        public WorkTask Task { get; }

        public ExecutionIndex Index { get; }

        public ExecutionRuntime Runtime { get; }

        public static Harness Create()
        {
            ExecutionIndex index = new();
            ExecutionRuntime runtime = new(new ExecutionDispatcher(), TestTime.Clock());
            StartInputs inputs = new(new PortName("目标"), "目标");
            FlowProvider provider = new(
                new CodeIdentity(),
                new CodeSubmission(),
                null,
                new CodeControls(),
                new CodePresentation(),
                new CodeRecords());
            WorkTask task = new(
                new TaskRegistry(index),
                runtime,
                new TaskId(1),
                inputs,
                FlowTexts.Empty,
                "代码任务",
                provider,
                new CodeState(inputs),
                definition: null,
                time: TestTime.Clock());

            return new Harness(task, index, runtime);
        }

        public IExecution Open()
        {
            ExecutionRequest request = new(
                new ExecutionOwnerId(Task.Id.Value),
                new ExecutionStepId("回话"),
                Executor,
                [new ExecutionInputPort(Input, ExecutionPortKind.Text, true, null)],
                [new ExecutionInputValue(Input, "目标", null)],
                [new ExecutionOutputPort(Conclusion, ExecutionPortKind.Text, true, false)]);
            IExecution execution = Index.Open(Task, request, Runtime.Create);
            Task.UnderLock(() =>
            {
                Task.AttachExecution(execution);

                return true;
            });

            return execution;
        }

        public static Task<ErrorOr<Success>> RunAsync(
            IExecution execution,
            IExecutionRunnerFactory factory) =>
            new ExecutionRuntime(new ExecutionDispatcher(), TestTime.Clock())
                .RunAsync(
                    execution,
                    new ExecutionInvocation(
                        execution.Request.Step,
                        Executor,
                        factory,
                        EmptyExecutionParameters.Instance));
    }
}
internal sealed class CodeIdentity : IFlowIdentity
{
    public const string Id = "code-test";

    public string DisplayName => "代码流程";

    public string Implementation => Id;

    public bool Claims(FlowName name) => name.Value == "目标";

    public bool Claims(FlowIdentity identity) =>
        identity.Kind == CodeFlowKind.Value && identity.Implementation == Id;
}

internal sealed class CodeState(StartInputs inputs) : IFlowState
{
    public StartInputs Inputs { get; } = inputs;
}

internal sealed class CodeSubmission : IFlowSubmission
{
    public ErrorOr<FlowSubmission> Prepare(TaskId id, FlowName name, StartInputs inputs, string? title) =>
        throw new NotSupportedException();

    public ErrorOr<FlowRestore> Restore(TaskRecord record) => throw new NotSupportedException();
}

internal sealed class CodeControls : IFlowControlFactory
{
    public IFlowControl CreateControl(ITaskFlowContext task) => throw new NotSupportedException();
}

internal sealed class CodeRecords : IFlowRecordSource
{
    public FlowRecord CaptureRecord(ITaskFlowContext task)
    {
        CodeState state = Assert.IsType<CodeState>(task.FlowState);

        return new FlowRecord(
            new FlowIdentity(new FlowName("目标"), CodeFlowKind.Value, CodeIdentity.Id),
            new CodeFlowDefinitionRecord(
                CodeIdentity.Id,
                new Dictionary<string, string> { ["mode"] = "test" }),
            new CodeFlowStateRecord(
                state.Inputs,
                FlowTexts.Empty,
                new Dictionary<string, string> { ["mode"] = "test" }));
    }
}

internal sealed class CodePresentation : IFlowPresentation
{
    public IFlowView CaptureView(ITaskFlowView task) =>
        new FlowView(
            "目标",
            CodeFlowKind.Value,
            null,
            [],
            [
                new FlowStepView(
                    "回话",
                    "回话",
                    "code",
                    FlowItemState.Done,
                    [new FlowPortView("输入", "Text", null)],
                    [new FlowPortView("结论", "Text", null)],
                    [],
                    10,
                    new ExecutorIdentity("code.test.runner")),
            ],
            [],
            new FlowImplementation(CodeIdentity.Id),
            FlowPageShapes.Block,
            []);

}

internal sealed class PortRunnerFactory(
    ExecutionPortName port,
    string text) : IExecutionRunnerFactory
{
    public IExecutionRunner Create(
        IExecutionParameters parameters,
        IExecutionRequestEntry requests) =>
        new PortRunner(requests, port, text);

    private sealed class PortRunner(
        IExecutionRequestEntry requests,
        ExecutionPortName port,
        string text) : IExecutionRunner
    {
        private readonly ExecutionReportSource _report = new(requests.Request.Executor);



        public ExecutionReport Report => _report.Report;

        public event Action? ReportChanged
        {
            add => _report.ReportChanged += value;
            remove => _report.ReportChanged -= value;
        }

        public async Task<ErrorOr<ExecutionOutput>> ExecuteAsync(CancellationToken cancellationToken)
        {
            await Task.Yield();
            ErrorOr<ExecutionStatus> submitted = requests.SubmitOutputs(
                [
                    new ExecutionOutputValue(
                        port,
                        $"{text}：{requests.Request.Text(new ExecutionPortName("输入"))}"),
                ]);

            return submitted.IsError
                ? submitted.ErrorsOrEmptyList
                : ExecutionOutput.FromPorts([]);
        }
    }
}

internal sealed class ThrowingRunnerFactory : IExecutionRunnerFactory
{
    public IExecutionRunner Create(
        IExecutionParameters parameters,
        IExecutionRequestEntry requests) =>
        throw new InvalidOperationException("测试执行器工厂失败。");
}

internal sealed class CannotCompleteRunnerFactory : IExecutionRunnerFactory
{
    public IExecutionRunner Create(
        IExecutionParameters parameters,
        IExecutionRequestEntry requests) =>
        new Runner(requests);

    private sealed class Runner(IExecutionRequestEntry requests) : IExecutionRunner
    {
        private readonly ExecutionReportSource _report = new(requests.Request.Executor);



        public ExecutionReport Report => _report.Report;

        public event Action? ReportChanged
        {
            add => _report.ReportChanged += value;
            remove => _report.ReportChanged -= value;
        }

        public async Task<ErrorOr<ExecutionOutput>> ExecuteAsync(CancellationToken cancellationToken)
        {
            await Task.Yield();
            ErrorOr<ExecutionStatus> reported = requests.ReportCannotComplete("缺少资料");

            return reported.IsError
                ? reported.ErrorsOrEmptyList
                : ExecutionOutput.FromPorts([]);
        }
    }
}
