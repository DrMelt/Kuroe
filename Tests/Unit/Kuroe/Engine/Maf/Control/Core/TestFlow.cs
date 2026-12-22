using ErrorOr;
using Kuroe.Kernel.Control.Contract;
using Kuroe.Kernel.Execution;
using Kuroe.Maf.Definition;
using Kuroe.Kernel.TaskModel.Contract;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Report;
using Kuroe.Kernel.Execution.Contract.Request;
using Kuroe.Kernel.Execution.Contract.Restore;
using Kuroe.Kernel.Execution.Contract.Runtime;
using Kuroe.Kernel.Execution.Contract.State;
using Kuroe.TestSupport;

namespace Kuroe.Maf.Control.Tests;

/// <summary>MAF 流程测试使用的定义、开始输入与可控执行器。</summary>
internal static class TestFlow
{
    internal static FlowName Name { get; } = new("测试");

    internal static FakeRunnerFactory Factory { get; } = new(() => new FakeRunner());

    internal static MafFlowDefinition Definition() => Definition(
        [
            Step("第一步", Factory),
            Step("第二步", Factory),
        ],
        [Edge("第一步", "第二步")]);

    internal static MafFlowDefinition Definition(FakeRunnerFactory factory) => Definition(
        [
            Step("第一步", factory),
            Step("第二步", factory),
        ],
        [Edge("第一步", "第二步")]);

    internal static MafFlowDefinition Definition(IReadOnlyList<MafStep> steps, IReadOnlyList<MafEdge> edges) =>
        new(
            Name,
            [
                new MafStartPort(new PortName("目标"), "默认目标"),
                new MafStartPort(MafFlowDefinition.ModelPort),
            ],
            steps,
            edges)
        {
            Description = "顺序编排",
        };

    internal static MafFlowDefinition SingleStep() => SingleStep(Factory);

    internal static MafFlowDefinition SingleStep(FakeRunnerFactory factory) => Definition(
        [Step("唯一", factory)],
        []);

    internal static MafFlowDefinition Fork() => Definition(
        [
            Step("起点", Factory),
            Step("左", Factory),
            Step("右", Factory),
        ],
        [Edge("起点", "左"), Edge("起点", "右")]);

    internal static MafStep Step(string id, FakeRunnerFactory factory) =>
        new(new MafNodeId(id), id, [new PortName("输出")], Invocation(factory), MafUpstreamInputs.Instance)
        {
            ModelPort = MafFlowDefinition.ModelPort,
            OutputPlan = [new MafOutputPort(new PortName("输出"), ExecutionPortKind.Text, Required: false)],
        };

    internal static MafEdge Edge(string from, string to) =>
        new(new MafNodeId(from), new MafNodeId(to));

    /// <summary>测试 MAF 步骤使用的执行器身份。</summary>
    internal static ExecutorIdentity Executor { get; } = new("maf.test.runner");

    internal static MafStepInvocationFactory Invocation(FakeRunnerFactory factory) =>
        new(Executor, factory, _ => EmptyExecutionParameters.Instance);

    internal static StartInputs Inputs() => new(
    [
        new StartInput(new PortName("目标"), "做点事"),
        new StartInput(MafFlowDefinition.ModelPort, "test-model"),
    ]);
}

/// <summary>建立测试运行器，保留建立的运行器供测试驱动，并支持恢复。</summary>
internal sealed class FakeRunnerFactory(Func<FakeRunner> create) : IExecutionRunnerFactory, IExecutionRestorer
{
    private readonly List<FakeRunner> _runners = [];

    internal IReadOnlyList<FakeRunner> Runners
    {
        get
        {
            lock (_runners)
            {
                return [.. _runners];
            }
        }
    }

    /// <summary>建立一个新的运行器。</summary>
    internal event Action<FakeRunner>? Created;

    public IExecutionRunner Create(
        IExecutionParameters parameters,
        IExecutionRequestEntry requests)
    {
        FakeRunner runner = create();
        runner.Requests = requests;
        lock (_runners)
        {
            _runners.Add(runner);
        }

        Created?.Invoke(runner);

        return runner;
    }

    public ErrorOr<IExecutionRestoreData> Prepare(ExecutionRestoreContext context) =>
        new TestRestoreData(context.Payload);

    public IExecutionRunner CreateRestored(
        ExecutionRestoreContext context,
        IExecutionRestoreData data,
        IExecutionRequestEntry requests)
    {
        FakeRunner runner = create();
        runner.Requests = requests;
        runner.Seed = data is TestRestoreData restored ? restored.Value : null;
        lock (_runners)
        {
            _runners.Add(runner);
        }

        Created?.Invoke(runner);

        return runner;
    }
}

/// <summary>测试恢复负载：原样携带来源恢复数据。</summary>
internal sealed record TestRestoreData(ExecutionRestoreState Value) : IExecutionRestoreData;

/// <summary>可控的测试运行器：可阻塞、可失败，成功时交回空端口，并上报恢复数据。</summary>
internal sealed class FakeRunner : IExecutionRunner, IExecutionRestoreDataSource
{
    private readonly ExecutionReportSource _report = new(TestFlow.Executor);
    private ExecutionRestoreState? _restoreData;

    /// <summary>恢复运行时拿到的来源恢复数据。</summary>
    internal ExecutionRestoreState? Seed { get; set; }

    /// <summary>本次执行上报的恢复数据，未设置时为不可恢复。</summary>
    public ExecutionRestoreState? RestoreData
    {
        get => _restoreData;
        set
        {
            _restoreData = value;
            RestoreDataChanged?.Invoke();
        }
    }

    /// <summary>恢复数据变化后触发。</summary>
    public event Action? RestoreDataChanged;

    /// <summary>本次执行的报告，测试可写入以验证报告随执行转出。</summary>
    public ExecutionReport Report
    {
        get => _report.Report;
        set => _report.Publish(value);
    }

    /// <summary>报告变化后触发。</summary>
    public event Action? ReportChanged
    {
        add => _report.ReportChanged += value;
        remove => _report.ReportChanged -= value;
    }

    internal bool Block { get; set; }

    internal string? Content { get; set; }

    /// <summary>非空时经请求入口交回这些端口产出，用于验证执行产出进入视图。</summary>
    internal IReadOnlyList<ExecutionOutputValue>? PortOutputs { get; set; }

    internal Error? Failure { get; set; }

    /// <summary>本次执行的请求入口，由工厂在建立运行器时给出。</summary>
    internal IExecutionRequestEntry? Requests { get; set; }

    /// <summary>非空时在收口前上报无法完成，用于验证执行核的失败语义。</summary>
    internal string? CannotCompleteReason { get; set; }

    /// <summary>上报后是否立即撤回。</summary>
    internal bool WithdrawsCannotComplete { get; set; }

    internal TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    internal TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public async Task<ErrorOr<ExecutionOutput>> ExecuteAsync(
        CancellationToken cancellationToken)
    {
        Started.TrySetResult();
        if (Block)
        {
            await Release.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
        }

        if (Failure is { } failure)
        {
            return failure;
        }

        if (Requests is { } requests && CannotCompleteReason is { } reason)
        {
            _ = requests.ReportCannotComplete(reason);
            if (WithdrawsCannotComplete)
            {
                _ = requests.WithdrawCannotComplete();
            }
        }

        if (Content is { } content)
        {
            return ExecutionOutput.FromContent(content);
        }

        // 完整性语义要求声明端口全部产出：契约端口交回，执行器端口随执行结果产出
        if (Requests is { } entry)
        {
            IReadOnlyList<ExecutionOutputPort> ports = entry.Request.OutputPorts;
            if (PortOutputs is { } outputs)
            {
                _ = entry.SubmitOutputs(outputs);
            }
            else
            {
                IReadOnlyList<ExecutionOutputValue> contract =
                    [.. ContractPorts(ports).Select(port => new ExecutionOutputValue(port.Name, Text(port)))];
                if (contract.Count > 0 && entry.ReadStatus().CannotComplete is null)
                {
                    _ = entry.SubmitOutputs(contract);
                }
            }

            return ExecutionOutput.FromPorts(
                [.. ExecutorPorts(ports).Select(port => new ExecutionOutputValue(port.Name, Text(port)))]);
        }

        return ExecutionOutput.FromPorts([]);
    }

    /// <summary>执行器输出端口。</summary>
    private static IReadOnlyList<ExecutionOutputPort> ExecutorPorts(IReadOnlyList<ExecutionOutputPort> ports) =>
        [.. ports.Where(port => port.Origin == ExecutionOutputOrigin.Executor)];

    /// <summary>契约输出端口。</summary>
    private static IReadOnlyList<ExecutionOutputPort> ContractPorts(IReadOnlyList<ExecutionOutputPort> ports) =>
        [.. ports.Where(port => port.Origin == ExecutionOutputOrigin.Contract)];

    /// <summary>端口取值：信号端口不给文本，其余给端口名。</summary>
    private static string? Text(ExecutionOutputPort port) =>
        port.Kind == ExecutionPortKind.Signal ? null : $"{port.Name.Value}产出";
}

/// <summary>只记录最后一次恢复计划的执行网关，其他调用表示测试越界。</summary>
internal sealed class RecordingGateway : ITaskExecutionGateway
{
    private readonly ExecutionRuntime _runtime = new(new ExecutionDispatcher(), TestTime.Clock());

    /// <summary>最后一次收到的恢复计划，没有恢复时为空。</summary>
    internal ExecutionRestorePlan? Plan { get; private set; }

    public IExecution Open(ITaskFlowContext owner, ExecutionRequest request) =>
        throw new NotSupportedException();

    public ErrorOr<(IExecution Execution, ITaskFlowContext Owner)> FindOwned(ExecutionId id) =>
        throw new NotSupportedException();

    public IExecution Restore(ExecutionRestorePlan plan)
    {
        Plan = plan;

        return _runtime.Restore(plan);
    }

    public ErrorOr<PreparedExecutionRestore> PrepareRestore(ExecutionRestoreContext context) =>
        throw new NotSupportedException();

    public Task<ErrorOr<Success>> RunAsync(
        IExecution execution,
        ExecutionInvocation invocation) => throw new NotSupportedException();

    public Task<ErrorOr<Success>> RunRestoreAsync(
        IExecution execution,
        IExecution source,
        PreparedExecutionRestore prepared) => throw new NotSupportedException();

    public void Interrupt(IExecution execution, string reason) => throw new NotSupportedException();

    public void Reject(IExecution execution, string reason) => throw new NotSupportedException();
}

/// <summary>只用于提交与装配测试的执行网关，任何调用都表示测试越界。</summary>
internal sealed class UnusedGateway : ITaskExecutionGateway
{
    public IExecution Open(ITaskFlowContext owner, ExecutionRequest request) =>
        throw new NotSupportedException();

    public ErrorOr<(IExecution Execution, ITaskFlowContext Owner)> FindOwned(ExecutionId id) =>
        throw new NotSupportedException();

    public IExecution Restore(ExecutionRestorePlan plan) => throw new NotSupportedException();

    public ErrorOr<PreparedExecutionRestore> PrepareRestore(ExecutionRestoreContext context) =>
        throw new NotSupportedException();

    public Task<ErrorOr<Success>> RunAsync(
        IExecution execution,
        ExecutionInvocation invocation) => throw new NotSupportedException();

    public Task<ErrorOr<Success>> RunRestoreAsync(
        IExecution execution,
        IExecution source,
        PreparedExecutionRestore prepared) => throw new NotSupportedException();

    public void Interrupt(IExecution execution, string reason) => throw new NotSupportedException();

    public void Reject(IExecution execution, string reason) => throw new NotSupportedException();
}
