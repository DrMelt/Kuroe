using ErrorOr;
using Kuroe.Flow.Control.Runtime;
using Kuroe.Flow.Control.Runtime.Graph;
using Kuroe.Flow.Graph.Shared.RuntimeGraph.Execution;
using Kuroe.Flow.Records.Shared;
using Kuroe.Flow.TestSupport;
using Kuroe.FlowDescription.Definition.Shared.Model;
using Kuroe.Host.Ability.Tool.Contract.Shared.Arguments;
using Kuroe.Host.Ability.Tool.Contract.Shared.Contracts;
using Kuroe.Host.Ability.Tool.Contract.Shared.Results;
using Kuroe.Host.Ability.Tool.Contract.Shared.Tools;
using Kuroe.Kernel.Control.Runtime;
using Kuroe.Kernel.Execution.Shared.Runtime;
using NeutralExecutionInputValue = Kuroe.Kernel.Execution.Shared.Ports.ExecutionInputValue;
using NeutralExecutionOrigin = Kuroe.Kernel.Execution.Shared.Ports.ExecutionOutputOrigin;
using NeutralExecutionOutput = Kuroe.Kernel.Execution.Shared.Ports.ExecutionOutput;
using NeutralExecutionOutputPort = Kuroe.Kernel.Execution.Shared.Ports.ExecutionOutputPort;
using NeutralExecutionOutputValue = Kuroe.Kernel.Execution.Shared.Ports.ExecutionOutputValue;
using NeutralExecutionParameters = Kuroe.Kernel.Execution.Shared.Request.IExecutionParameters;
using NeutralExecutionPortName = Kuroe.Kernel.Execution.Shared.Ports.ExecutionPortName;
using NeutralExecutionReport = Kuroe.Kernel.Execution.Shared.Report.ExecutionReport;
using NeutralExecutionReportSource = Kuroe.Kernel.Execution.Shared.Report.ExecutionReportSource;
using NeutralExecutionRequest = Kuroe.Kernel.Execution.Shared.Request.ExecutionRequest;
using NeutralExecutionRestoreContext = Kuroe.Kernel.Execution.Shared.Restore.ExecutionRestoreContext;
using NeutralExecutionRestoreData = Kuroe.Kernel.Execution.Shared.Restore.IExecutionRestoreData;
using NeutralExecutionRestoreDataSource = Kuroe.Kernel.Execution.Shared.Restore.IExecutionRestoreDataSource;
using NeutralExecutionRestorer = Kuroe.Kernel.Execution.Shared.Restore.IExecutionRestorer;
using NeutralExecutionRestoreState = Kuroe.Kernel.Execution.Shared.Restore.ExecutionRestoreState;
using NeutralExecutionRunner = Kuroe.Kernel.Execution.Shared.Runtime.IExecutionRunner;
using NeutralExecutionRunnerFactory = Kuroe.Kernel.Execution.Shared.Runtime.IExecutionRunnerFactory;
using NeutralExecutionUsage = Kuroe.Kernel.Execution.Shared.Usage.ExecutionUsage;
using NeutralExecutionUsageSource = Kuroe.Kernel.Execution.Shared.Runtime.IExecutionUsageSource;
using NeutralExecutionValuePart = Kuroe.Kernel.Execution.Shared.Ports.ExecutionValuePart;
using NeutralExecutorIdentity = Kuroe.Kernel.Execution.Shared.Identity.ExecutorIdentity;
using NeutralPortKind = Kuroe.Kernel.Execution.Shared.Ports.ExecutionPortKind;

namespace Kuroe.Integration.Tests.Support;

/// <summary>不接模型的执行器：按节点产出要求交回端口取值，按声明收口，并提供恢复能力。</summary>
public sealed class FakeRunner : NeutralExecutionRunnerFactory, NeutralExecutionRestorer
{
    private readonly Lock _gate = new();
    private readonly Dictionary<string, int> _rounds = [];
    private readonly Dictionary<ExecutionId, IExecutionRequestEntry> _entries = [];

    /// <summary>本执行器看到的该目标轮次，按执行序列递增。</summary>
    private int NextRound(string target)
    {
        lock (_gate)
        {
            int round = _rounds.GetValueOrDefault(target) + 1;
            _rounds[target] = round;

            return round;
        }
    }
    private readonly List<IGraphExecution> _started = [];

    /// <summary>执行闸门：替身执行器在此登记进入并保持，测试等待进入并放行。</summary>
    public IExecutionGate Gate { get; } = new ExecutionGate();

    /// <summary>执行索引，用于按执行号取执行对象供测试断言。</summary>
    public ExecutionIndex? Executions { get; set; }

    /// <summary>按执行请求入口创建契约函数的工厂。</summary>
    public Func<IExecutionRequestEntry, IReadOnlyList<ToolFunction>>? ContractToolFactory { get; set; }

    /// <summary>声明需交回输出端口的执行节点交回的命名段。空时按执行声明的端口逐个生成，形状见 <see cref="PortValuesFor"/>。</summary>
    public string PortValuesJson { get; set; } = string.Empty;

    /// <summary>按执行生成端口值 JSON，设置后优先于 <see cref="PortValuesJson"/> 与默认逐端口名生成；返回 null 时回退。用于按执行轮次区分端口内容的装配。</summary>
    public Func<IGraphExecution, string?>? PortValuesJsonFor { get; set; }

    /// <summary>输出端口节点是否交回命名段，关掉用于验证未收口。</summary>
    public bool SubmitsPorts { get; set; } = true;

    /// <summary>是否上报本轮无法完成，默认不上报，即按本轮交回的内容收口。</summary>
    public bool CannotComplete { get; set; }

    /// <summary>上报无法完成时给出的原因。</summary>
    public string CannotCompleteReason { get; set; } = "缺少输入资料";

    /// <summary>上报无法完成发生在交回端口之前；默认在交回端口之后上报。用于验证上报后拒绝交回。</summary>
    public bool ReportsBeforeSubmitting { get; set; }

    /// <summary>上报无法完成后立即撤回，用于验证撤回后可以交回端口。</summary>
    public bool WithdrawsCannotComplete { get; set; }

    /// <summary>只有声明了必填输出端口的执行才上报，用于只验证端口节点的上报语义。</summary>
    public bool ReportsOnPortNodesOnly { get; set; }

    /// <summary>端口节点连续提交两次取值，第二次用于验证覆盖与分次提交。</summary>
    public bool DoubleSubmitPorts { get; set; }

    /// <summary>第二次提交使用的端口值 JSON，未设置时沿用第一次的值。</summary>
    public string? SecondPortValuesJson { get; set; }

    /// <summary>持有期间忽略执行的取消，用于构造暂停与收口之间的竞态。</summary>
    public bool IgnoreCancellationWhileHeld { get; set; }

    /// <summary>按声明的端口生成提交文本：承载内容的端口给同名校验文本，Signal 端口只给端口名；触发端口写成带触发位的对象。</summary>
    private static string PortValuesFor(IReadOnlyList<NeutralExecutionOutputPort> ports)
    {
        string body = string.Join(", ", ports.Select(PortValueJson));

        return "{ " + body + " }";
    }

    private static string PortValueJson(NeutralExecutionOutputPort port)
    {
        string name = port.Name.Value;
        string text = port.Kind == NeutralPortKind.Text ? $"{name}产出" : string.Empty;
        if (port.CarriesTrigger)
        {
            return port.Kind == NeutralPortKind.Text
                ? $"\"{name}\": {{ \"text\": \"{text}\", \"trigger\": true }}"
                : $"\"{name}\": {{ \"trigger\": true }}";
        }

        return $"\"{name}\": \"{text}\"";
    }

    /// <summary>命中条件的执行返回模拟失败，用于验证失败后的重新执行。</summary>
    public Func<IGraphExecution, bool>? FailsWhen { get; set; }

    /// <summary>本轮回复文本，经过程记录与过程播发送出，缺省为节点路径加产出。</summary>
    public Func<IGraphExecution, string>? Reply { get; set; }

    /// <summary>代码流程执行的回复文本，按中性执行给出。</summary>
    public Func<Kernel.Execution.Shared.State.IExecution, string>? CodeReply { get; set; }

    /// <summary>代码流程执行期间写进过程记录的内容。</summary>
    internal Action<Kernel.Execution.Shared.State.IExecution, RecordingJournal>? CodeEmits { get; set; }

    /// <summary>代码流程的执行观察点，按进入顺序。</summary>
    public IReadOnlyList<Kernel.Execution.Shared.State.IExecution> StartedCode
    {
        get
        {
            lock (_gate)
            {
                return [.. _startedCode];
            }
        }
    }

    private readonly List<Kernel.Execution.Shared.State.IExecution> _startedCode = [];

    /// <summary>本次执行期间写进过程记录的内容，用于断言记录与过程事件。</summary>
    internal Action<IGraphExecution, RecordingJournal>? Emits { get; set; }

    /// <summary>提交类工具的返回文本，用于断言校验结果。</summary>
    public List<string> Submissions => [.. _submissions];

    private readonly System.Collections.Concurrent.ConcurrentQueue<string> _submissions = new();

    /// <summary>每个执行的观察点，用于断言上下文与执行顺序。</summary>
    public IReadOnlyList<IGraphExecution> Started
    {
        get
        {
            lock (_gate)
            {
                return [.. _started];
            }
        }
    }

    /// <summary>执行器上报的模型请求用量，不设置时表示没有请求。</summary>
    public NeutralExecutionUsage Usage { get; set; } = NeutralExecutionUsage.None;

    /// <summary>执行器上报的恢复数据，未设置时不可恢复。</summary>
    public NeutralExecutionRestoreState? RestoreData { get; set; }

    /// <summary>按执行器身份给出报告，未给出时按未记录报告交回。用于让替身交回指定执行器格式的报告。</summary>
    public Func<NeutralExecutorIdentity, NeutralExecutionReport?>? ReportFor { get; set; }

    /// <summary>各次执行收到的恢复数据，普通启动为空，按建立顺序。</summary>
    public IReadOnlyList<NeutralExecutionRestoreState?> Starts
    {
        get
        {
            lock (_gate)
            {
                return [.. _starts];
            }
        }
    }

    private readonly List<NeutralExecutionRestoreState?> _starts = [];
    private readonly List<NeutralExecutionParameters> _parameters = [];

    /// <summary>各次执行收到的执行参数，按建立顺序。</summary>
    public IReadOnlyList<NeutralExecutionParameters> StartedParameters
    {
        get
        {
            lock (_gate)
            {
                return [.. _parameters];
            }
        }
    }

    public NeutralExecutionRunner Create(
        NeutralExecutionParameters parameters,
        IExecutionRequestEntry requests)
    {
        lock (_gate)
        {
            _starts.Add(null);
            _parameters.Add(parameters);
            _entries[requests.Id] = requests;
        }

        return new Run(this, requests);
    }

    /// <summary>按执行号取本次执行的请求入口。</summary>
    public IExecutionRequestEntry EntryFor(ExecutionId execution)
    {
        lock (_gate)
        {
            return _entries.TryGetValue(execution, out IExecutionRequestEntry? entry)
                ? entry
                : throw new InvalidOperationException($"没有执行 {execution} 的请求入口。");
        }
    }

    public ErrorOr<NeutralExecutionRestoreData> Prepare(NeutralExecutionRestoreContext context)
    {
        lock (_gate)
        {
            _prepareCount++;
        }

        return new TestRestoreData(context.Payload);
    }

    /// <summary>准备过恢复计划的次数。</summary>
    public int PrepareCount
    {
        get
        {
            lock (_gate)
            {
                return _prepareCount;
            }
        }
    }

    private int _prepareCount;

    public NeutralExecutionRunner CreateRestored(
        NeutralExecutionRestoreContext context,
        NeutralExecutionRestoreData data,
        IExecutionRequestEntry requests)
    {
        lock (_gate)
        {
            _starts.Add(data is TestRestoreData restored
                ? new NeutralExecutionRestoreState(restored.Value.Format, restored.Value.Payload)
                : null);
            _entries[requests.Id] = requests;
        }

        return new Run(this, requests);
    }

    private async Task<ErrorOr<NeutralExecutionOutput>> ExecuteAsync(
        IExecutionRequestEntry requests,
        RecordingJournal journal,
        CancellationToken cancellationToken)
    {
        ExecutionId execution = requests.Id;
        NeutralExecutionRequest request = requests.Request;
        ExecutionIndex executions = Executions
            ?? throw new InvalidOperationException("测试环境没有提供执行索引。");
        IGraphExecution? started = FindGraphExecution(executions, execution);
        if (started is null)
        {
            return await ExecuteCodeAsync(requests, journal, cancellationToken).ConfigureAwait(false);
        }

        NodePath node = GraphRecordSteps.Parse(request.Step);

        lock (_gate)
        {
            _started.Add(started);
        }

        ExecutionHandle handle = Gate.Arrive(execution, node, NextRound(request.Step.Value));
        try
        {
            Emits?.Invoke(started, journal);

            Task opened = Gate.WaitOpen(handle);
            await (IgnoreCancellationWhileHeld ? opened : opened.WaitAsync(cancellationToken));

            IReadOnlyList<NeutralExecutionOutputPort> requiredPorts =
                [.. request.OutputPorts.Where(port => port.Required)];
            IReadOnlyList<ToolFunction> contractTools = ContractToolFactory?.Invoke(requests) ?? [];
            bool reports = CannotComplete
                && (!ReportsOnPortNodesOnly || requiredPorts.Count > 0);
            if (reports && ReportsBeforeSubmitting)
            {
                ReportCannotComplete(contractTools);
                if (WithdrawsCannotComplete)
                {
                    _submissions.Enqueue(Call(
                        Tool(contractTools, ContractToolPaths.WithdrawCannotComplete),
                        []));
                }
            }

            if (requiredPorts.Count > 0 && SubmitsPorts)
            {
                string json = PortValuesJsonFor?.Invoke(started)
                    ?? (PortValuesJson.Length > 0 ? PortValuesJson : PortValuesFor(requiredPorts));
                ToolFunction portTool = Tool(contractTools, ContractToolPaths.Port);
                _submissions.Enqueue(Call(portTool, new Dictionary<string, object?> { ["valuesJson"] = json }));
                if (DoubleSubmitPorts)
                {
                    _submissions.Enqueue(Call(
                        portTool,
                        new Dictionary<string, object?> { ["valuesJson"] = SecondPortValuesJson ?? json }));
                }
            }

            if (reports && !ReportsBeforeSubmitting)
            {
                ReportCannotComplete(contractTools);
            }

            if (FailsWhen?.Invoke(started) == true)
            {
                return Error.Failure("模拟执行器失败");
            }

            string reply = Reply?.Invoke(started) ?? $"{node}产出";
            journal.AppendContent(ProcessContentKind.Reply, reply);

            // 完整性语义要求执行请求声明的输出端口全部产出：执行器端口总产出，未交回的契约端口补交
            if (SubmitsPorts && !reports)
            {
                IReadOnlyList<NeutralExecutionOutputPort> missing =
                    [.. request.OutputPorts.Where(port =>
                        port.Origin == NeutralExecutionOrigin.Contract
                        && requests.ReadStatus().OutstandingOutputs.Contains(port.Name))];
                if (missing.Count > 0)
                {
                    string json = PortValuesJsonFor?.Invoke(started)
                        ?? (PortValuesJson.Length > 0 ? PortValuesJson : PortValuesFor(missing));
                    _submissions.Enqueue(Call(
                        Tool(contractTools, ContractToolPaths.Port),
                        new Dictionary<string, object?> { ["valuesJson"] = json }));
                }
            }

            return NeutralExecutionOutput.FromPorts(ExecutorOutputs(request));
        }
        finally
        {
            Gate.Leave(handle);
        }
    }

    /// <summary>按执行器端口生成假执行器产出，Context 端口只取 Context 输入。</summary>
    private static List<NeutralExecutionOutputValue> ExecutorOutputs(NeutralExecutionRequest request)
    {
        HashSet<NeutralExecutionPortName> contextPorts =
        [
            .. request.InputPorts
                .Where(port => port.Kind == NeutralPortKind.Context)
                .Select(port => port.Name),
        ];
        List<NeutralExecutionOutputValue> outputs = [];
        foreach (NeutralExecutionOutputPort port in request.OutputPorts.Where(port =>
            port.Origin == NeutralExecutionOrigin.Executor))
        {
            if (port.Kind == NeutralPortKind.Context)
            {
                List<NeutralExecutionValuePart> parts = [];
                foreach (NeutralExecutionInputValue input in request.Inputs
                    .Where(input => contextPorts.Contains(input.Port)))
                {
                    if (input.Parts.Count > 0)
                    {
                        parts.AddRange(input.Parts);
                    }
                    else if (input.Text.Length > 0)
                    {
                        parts.Add(new NeutralExecutionValuePart(input.Text, input.Source, input.SourceKey));
                    }
                }

                string text = string.Join("\n\n", parts.Select(part => part.Text).Where(value => value.Length > 0));
                outputs.Add(new NeutralExecutionOutputValue(port.Name, text)
                {
                    Parts = parts,
                });
            }
            else
            {
                outputs.Add(new NeutralExecutionOutputValue(
                    port.Name,
                    port.Kind == NeutralPortKind.Text ? $"{port.Name.Value}产出" : null));
            }
        }

        return outputs;
    }

    /// <summary>按执行号取图侧执行；不是图流程执行时为空。</summary>
    private static GraphExecution? FindGraphExecution(ExecutionIndex executions, ExecutionId execution)
    {
        ErrorOr<(Kernel.Execution.Shared.State.IExecution Execution, Kernel.Control.Shared.ITaskFlowContext Owner)> found =
            executions.FindOwned(new ExecutionId(execution.Value));
        if (found.IsError || found.Value.Owner.FlowState is not IGraphFlowState state)
        {
            return null;
        }

        return state.Executions.FirstOrDefault(candidate => candidate.Id.Value == execution.Value);
    }

    /// <summary>代码流程执行：不依赖图侧执行对象，直接按中性执行记录收口。</summary>
    private async Task<ErrorOr<NeutralExecutionOutput>> ExecuteCodeAsync(
        IExecutionRequestEntry requests,
        RecordingJournal journal,
        CancellationToken cancellationToken)
    {
        ExecutionId execution = requests.Id;
        NeutralExecutionRequest request = requests.Request;
        ExecutionIndex executions = Executions
            ?? throw new InvalidOperationException("测试环境没有提供执行索引。");
        ErrorOr<(Kernel.Execution.Shared.State.IExecution Execution, Kernel.Control.Shared.ITaskFlowContext Owner)> found =
            executions.FindOwned(requests.Id);
        if (found.IsError)
        {
            return found.ErrorsOrEmptyList;
        }

        Kernel.Execution.Shared.State.IExecution started = found.Value.Execution;
        lock (_gate)
        {
            _startedCode.Add(started);
        }

        NodePath node = new(
            [.. request.Step.Value
                .Split('/', StringSplitOptions.RemoveEmptyEntries)
                .Select(level => new NodeLabel(Uri.UnescapeDataString(level)))]);
        ExecutionHandle handle = Gate.Arrive(execution, node, NextRound(request.Step.Value));
        try
        {
            await Gate.WaitOpen(handle).WaitAsync(cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            CodeEmits?.Invoke(started, journal);
            string reply = CodeReply?.Invoke(started) ?? "回复";
            journal.AppendContent(ProcessContentKind.Reply, reply);

            return NeutralExecutionOutput.FromPorts([]);
        }
        finally
        {
            Gate.Leave(handle);
        }
    }

    /// <summary>按模型调用上报工具的方式记录回执，原因取当前配置。</summary>
    private void ReportCannotComplete(IReadOnlyList<ToolFunction> contractTools) =>
        _submissions.Enqueue(Call(
            Tool(contractTools, ContractToolPaths.CannotComplete),
            new Dictionary<string, object?> { ["reason"] = CannotCompleteReason }));

    /// <summary>按模型调用工具的方式取回执文本，实参按参数名给出。</summary>
    private static string Call(ToolFunction function, Dictionary<string, object?> arguments)
    {
        string json = ToolResult.Render(function.Invoke(new ToolCallArguments(arguments)));
        using System.Text.Json.JsonDocument document = System.Text.Json.JsonDocument.Parse(json);

        if (document.RootElement.TryGetProperty("data", out System.Text.Json.JsonElement data)
            && data.TryGetProperty("guidance", out System.Text.Json.JsonElement guidance))
        {
            return guidance.GetString() ?? string.Empty;
        }

        return document.RootElement.TryGetProperty("errors", out System.Text.Json.JsonElement errors)
            && errors.GetArrayLength() > 0
                ? errors[0].GetProperty("message").GetString() ?? string.Empty
                : json;
    }

    /// <summary>按契约路径取工具函数。</summary>
    private static ToolFunction Tool(IReadOnlyList<ToolFunction> functions, string path) =>
        functions.Single(function => function.Definition.Path.Value == path);

    /// <summary>一次执行的运行器：过程记录随执行建立，运行委托给共享的假执行器状态。</summary>
    private sealed class Run(FakeRunner owner, IExecutionRequestEntry requests)
        : NeutralExecutionRunner, NeutralExecutionUsageSource, NeutralExecutionRestoreDataSource
    {
        private readonly RecordingJournal _journal = new();
        private readonly IExecutionRequestEntry _requests = requests;
        private readonly NeutralExecutionReportSource _report = new(new NeutralExecutorIdentity("integration.fake.runner"));

        public IProcessJournal Journal => _journal;

        public NeutralExecutionReport Report =>
            owner.ReportFor?.Invoke(_requests.Request.Executor)
            ?? NeutralExecutionReport.NotRecorded(_requests.Request.Executor);

        public event Action? ReportChanged
        {
            add => _report.ReportChanged += value;
            remove => _report.ReportChanged -= value;
        }

        public NeutralExecutionUsage Usage => owner.Usage;

        public NeutralExecutionRestoreState? RestoreData =>
            owner.RestoreData is { } data
                ? new NeutralExecutionRestoreState(data.Format, data.Payload)
                : null;

        public event Action? RestoreDataChanged
        {
            add => _ = value;
            remove => _ = value;
        }

        public async Task<ErrorOr<NeutralExecutionOutput>> ExecuteAsync(
            CancellationToken cancellationToken)
        {
            ErrorOr<NeutralExecutionOutput> outcome = await owner.ExecuteAsync(
                _requests,
                _journal,
                cancellationToken).ConfigureAwait(false);

            return outcome.IsError
                ? outcome.ErrorsOrEmptyList
                : outcome.Value;
        }
    }

    private sealed record TestRestoreData(NeutralExecutionRestoreState Value) : NeutralExecutionRestoreData;
}
