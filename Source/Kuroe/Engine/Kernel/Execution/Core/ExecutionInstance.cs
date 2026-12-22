using ErrorOr;
using Kuroe.Kernel.Execution.Contract;
using Kuroe.Kernel.Execution.Contract.ErrorModel;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.Record;
using Kuroe.Kernel.Execution.Contract.Output;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Report;
using Kuroe.Kernel.Execution.Contract.Request;
using Kuroe.Kernel.Execution.Contract.Restore;
using Kuroe.Kernel.Execution.Contract.Rule;
using Kuroe.Kernel.Execution.Contract.Runtime;
using Kuroe.Kernel.Execution.Contract.State;
using Kuroe.Kernel.Execution.Contract.Usage;
namespace Kuroe.Kernel.Execution;

/// <summary>一次执行的状态机：排队、运行、收口、中断与过程记录写入口转发。执行只使用执行请求与中性产出，不读取节点与图。
/// 本轮以输出状态为准：已产出端口按产出方分段，无法完成上报与之同为一身。</summary>
internal sealed class ExecutionInstance : IExecution, IProcessRecordAttachable, IDisposable
{
    private readonly Lock _gate = new();
    private readonly CancellationTokenSource _cancellation = new();
    private readonly TimeProvider _time;
    private IProcessRecordWriter? _writer;
    private ExecutionState _state = ExecutionState.Queued;
    private string _progress = string.Empty;
    private DateTimeOffset? _startedAt;
    private DateTimeOffset? _finishedAt;
    private readonly List<ExecutionFailure> _failures = [];
    private ExecutionUsage _usage = ExecutionUsage.None;
    private ExecutionRestoreState? _restoreData;
    private IExecutionUsageSource? _usageReader;
    private IExecutionRestoreDataSource? _restoreReader;
    private ExecutionOutputState _outputs = ExecutionOutputState.Empty;
    private ExecutionReport _report;
    private IExecutionReportSource? _reportSource;
    private ExecutionId? _continuedFrom;
    private string _interruptReason = "已中断。";
    private bool _startedNotified;

    /// <summary>建立一次排队中的执行。</summary>
    internal ExecutionInstance(ExecutionId id, ExecutionRequest request, TimeProvider time)
        : this(id, request, time.GetUtcNow(), time)
    {
    }

    /// <summary>建立一次指定创建时刻的排队执行。</summary>
    internal ExecutionInstance(ExecutionId id, ExecutionRequest request, DateTimeOffset createdAt, TimeProvider time)
    {
        Id = id;
        Request = request;
        CreatedAt = createdAt;
        _report = ExecutionReport.NotRecorded(request.Executor);
        _time = time;
        CancellationToken = _cancellation.Token;
    }

    /// <inheritdoc/>
    public ExecutionId Id { get; }

    /// <inheritdoc/>
    public ExecutionRequest Request { get; }

    /// <inheritdoc/>
    public DateTimeOffset CreatedAt { get; }

    /// <inheritdoc/>
    public ExecutionState State
    {
        get
        {
            lock (_gate)
            {
                return _state;
            }
        }
    }

    /// <inheritdoc/>
    public bool IsLive => State.IsLive();

    /// <inheritdoc/>
    public CancellationToken CancellationToken { get; }

    /// <summary>释放中断令牌源。收口后再次调用无效果。</summary>
    public void Dispose() => _cancellation.Dispose();

    /// <inheritdoc/>
    public event Action? Changed;

    /// <inheritdoc/>
    public event Action? Started;

    /// <inheritdoc/>
    public event Action? RestoreDataChanged;

    /// <summary>本次执行的输出状态：已产出端口与无法完成上报。</summary>
    internal ExecutionOutputState Outputs
    {
        get
        {
            lock (_gate)
            {
                return _outputs;
            }
        }
    }

    /// <summary>进入运行态。</summary>
    internal void MarkRunning()
    {
        bool started;
        lock (_gate)
        {
            if (_state.IsSettled())
            {
                return;
            }

            _state = ExecutionState.Running;
            _startedAt ??= _time.GetUtcNow();
            started = !_startedNotified;
            _startedNotified = true;
        }

        if (started)
        {
            Started?.Invoke();
        }

        Changed?.Invoke();
    }

    /// <summary>本次执行是否已附加记录写入口。</summary>
    internal bool HasRecordWriter
    {
        get
        {
            lock (_gate)
            {
                return _writer is not null;
            }
        }
    }

    /// <summary>附加本次执行的记录写入口，过程通知转给订阅者。</summary>
    public void AttachRecordWriter(IProcessRecordWriter writer)
    {
        lock (_gate)
        {
            _writer = writer;
        }

        writer.ProgressReported += UpdateProgress;
    }

    /// <summary>追加一条执行记录，并作为过程条目即时呈现。收口后写入被拒绝。</summary>
    internal void AppendEntry(
        string format,
        string label,
        string text,
        string payload,
        ProcessRecordLevel level) =>
        RecordWriter()?.AppendEntry(format, label, text, payload, level);

    /// <summary>追加一条执行记录，只进入任务记录。收口后写入被拒绝。</summary>
    internal void AppendRecord(
        string format,
        string label,
        string text,
        string payload,
        ProcessRecordLevel level) =>
        RecordWriter()?.AppendRecord(format, label, text, payload, level);

    /// <summary>追加一段连续文本。收口后写入被拒绝。</summary>
    internal void AppendContent(string format, string label, string delta) =>
        RecordWriter()?.AppendContent(format, label, delta);

    /// <summary>报告当前活动。收口后写入被拒绝。</summary>
    internal void ReportProgress(string text) =>
        RecordWriter()?.ReportProgress(text);

    /// <summary>取本轮的记录写入口：未附加时报错，收口后不再接受写入。</summary>
    private IProcessRecordWriter? RecordWriter()
    {
        lock (_gate)
        {
            if (_state.IsSettled())
            {
                return null;
            }

            return _writer ?? throw new InvalidOperationException("执行未附加记录写入口。");
        }
    }

    /// <summary>附加本次执行的用量来源，快照读取其当前累计。</summary>
    internal void AttachUsageReader(IExecutionUsageSource reader)
    {
        lock (_gate)
        {
            _usageReader = reader;
        }
    }

    /// <summary>记下本次执行的最终用量并解除用量来源。</summary>
    internal void SettleUsage(ExecutionUsage usage)
    {
        lock (_gate)
        {
            _usage = usage;
            _usageReader = null;
        }
    }

    /// <summary>本次执行的执行器报告，任何时刻都可读。</summary>
    public ExecutionReport Report
    {
        get
        {
            lock (_gate)
            {
                return _report;
            }
        }
    }

    /// <summary>附加运行器的报告读取面，报告变化经执行变更通知转给订阅者。报告的执行器身份必须与请求一致。</summary>
    internal void AttachReportSource(IExecutionReportSource source)
    {
        ExecutionReport report = source.Report;
        if (report.Executor != Request.Executor)
        {
            throw new InvalidOperationException(
                $"报告的执行器 {report.Executor} 与请求的执行器 {Request.Executor} 不一致。");
        }

        source.ReportChanged += OnReportChanged;
        lock (_gate)
        {
            _reportSource = source;
            _report = source.Report;
        }

        Changed?.Invoke();
    }

    /// <summary>记下运行器的最终报告并解除读取面，执行器未给出报告时保留未记录。</summary>
    internal void SettleReport()
    {
        IExecutionReportSource? source;
        lock (_gate)
        {
            source = _reportSource;
            _reportSource = null;
        }

        if (source is null)
        {
            return;
        }

        source.ReportChanged -= OnReportChanged;

        ExecutionReport report = source.Report;
        bool changed;
        lock (_gate)
        {
            changed = !Equals(report, _report);
            _report = report;
        }

        if (changed)
        {
            Changed?.Invoke();
        }
    }

    private void OnReportChanged()
    {
        IExecutionReportSource? source;
        lock (_gate)
        {
            source = _reportSource;
        }

        if (source is null)
        {
            return;
        }

        ExecutionReport report = source.Report;
        lock (_gate)
        {
            if (!ReferenceEquals(_reportSource, source))
            {
                return;
            }

            if (Equals(report, _report))
            {
                return;
            }

            _report = report;
        }

        Changed?.Invoke();
    }

    /// <summary>本次执行保留的恢复数据。</summary>
    public ExecutionRestoreState? RestoreData
    {
        get
        {
            lock (_gate)
            {
                return _restoreData;
            }
        }
    }

    /// <summary>记下恢复数据，变化时通知。</summary>
    internal void SetRestoreData(ExecutionRestoreState? data)
    {
        bool changed;
        lock (_gate)
        {
            changed = !Equals(data, _restoreData);
            _restoreData = data;
        }

        if (changed)
        {
            RestoreDataChanged?.Invoke();
        }
    }

    /// <summary>附加运行器的恢复数据读取面。</summary>
    internal void AttachRestoreDataReader(IExecutionRestoreDataSource reader)
    {
        lock (_gate)
        {
            _restoreReader = reader;
        }

        SetRestoreData(reader.RestoreData);
        reader.RestoreDataChanged += OnRestoreDataChanged;
    }

    /// <summary>记下运行器的最终恢复数据并解除读取面。</summary>
    internal void SettleRestoreData(IExecutionRestoreDataSource? reader)
    {
        reader?.RestoreDataChanged -= OnRestoreDataChanged;
        lock (_gate)
        {
            _restoreReader = null;
        }

        SetRestoreData(reader?.RestoreData);
    }

    private void OnRestoreDataChanged()
    {
        IExecutionRestoreDataSource? reader;
        lock (_gate)
        {
            reader = _restoreReader;
        }

        SetRestoreData(reader?.RestoreData);
    }

    /// <summary>本次执行从哪次执行恢复。</summary>
    public ExecutionId? ContinuedFrom
    {
        get
        {
            lock (_gate)
            {
                return _continuedFrom;
            }
        }
    }

    /// <summary>本次执行的本轮契约状态，由输出状态派生：契约段与上报位。</summary>
    public ExecutionContract Contract
    {
        get
        {
            lock (_gate)
            {
                return ExecutionContractRules.Of(_outputs);
            }
        }
    }

    /// <summary>本次执行的最终产出，只在成功收口后由输出状态与执行请求的输出端口按声明序装配。</summary>
    public ExecutionOutput? Output
    {
        get
        {
            lock (_gate)
            {
                return _state == ExecutionState.Succeeded
                    ? ExecutionOutputRules.Assemble(Request, _outputs.Outputs)
                    : null;
            }
        }
    }

    /// <summary>记下从哪次执行恢复，并继承来源执行的契约段。执行器段不继承：本轮执行器产出由本次执行自己给出。</summary>
    internal void ContinueFrom(ExecutionInstance source)
    {
        ExecutionOutputState inherited;
        lock (source._gate)
        {
            inherited = source._outputs;
        }

        lock (_gate)
        {
            _continuedFrom = source.Id;
            _outputs = new ExecutionOutputState(
                ExecutionOutputCache.Empty.WriteTo(
                    ExecutionOutputOrigin.Contract,
                    [.. inherited.Outputs.ContractOutputs.Values]),
                inherited.CannotComplete);
        }
    }

    /// <summary>交回端口产出，已交回的端口由本次值覆盖；写入后按临时校验判定规则，成功时给出提交后的本轮契约状态。
    /// 规则不成立时原样交回错误且保留已合并的端口值，后续交回可覆盖修正。</summary>
    internal ErrorOr<ExecutionStatus> SubmitOutputs(IReadOnlyList<ExecutionOutputValue> values)
    {
        lock (_gate)
        {
            if (!_state.IsLive())
            {
                return Error.Validation(ExecutionCoreErrorCodes.ToolArgument, "只有进行中的执行能提交端口产出。");
            }

            if (_outputs.CannotComplete is { } report)
            {
                return Error.Validation(
                    ExecutionCoreErrorCodes.ToolArgument,
                    $"本轮已上报无法完成：{report.Reason}。撤回后才能交回端口产出。");
            }

            ErrorOr<IReadOnlyDictionary<ExecutionPortName, ExecutionOutputValue>> merged =
                ExecutionContractRules.MergeOutputs(Request, _outputs.Outputs.ContractOutputs, values);
            if (merged.IsError)
            {
                return merged.ErrorsOrEmptyList;
            }

            _outputs = _outputs with
            {
                Outputs = _outputs.Outputs.WriteTo(
                    ExecutionOutputOrigin.Contract,
                    [.. merged.Value.Values]),
            };

            ErrorOr<Success> rules = ExecutionRuleEvaluator.Evaluate(
                Request,
                _outputs.Outputs,
                ExecutionValidationStage.Provisional);
            if (rules.IsError)
            {
                return rules.ErrorsOrEmptyList;
            }

            return ExecutionStatus.Of(Request, _outputs, _state);
        }
    }

    /// <summary>上报本轮无法完成并给出原因，成功时给出上报后的本轮契约状态。</summary>
    internal ErrorOr<ExecutionStatus> ReportCannotComplete(string reason)
    {
        lock (_gate)
        {
            if (!_state.IsLive())
            {
                return Error.Validation(ExecutionCoreErrorCodes.ToolArgument, "只有进行中的执行能上报无法完成。");
            }

            ErrorOr<CannotCompleteReport> report = CannotCompleteReport.Create(reason);
            if (report.IsError)
            {
                return report.ErrorsOrEmptyList;
            }

            if (_outputs.Outputs.ContractOutputs.Count > 0)
            {
                return Error.Validation(ExecutionCoreErrorCodes.ToolArgument, "本轮已交回端口产出，不能上报无法完成。");
            }

            _outputs = _outputs with { CannotComplete = report.Value };

            return ExecutionStatus.Of(Request, _outputs, _state);
        }
    }

    /// <summary>撤回本轮无法完成的上报，成功时给出撤回后的本轮契约状态。</summary>
    internal ErrorOr<ExecutionStatus> WithdrawCannotComplete()
    {
        lock (_gate)
        {
            if (!_state.IsLive())
            {
                return Error.Validation(ExecutionCoreErrorCodes.ToolArgument, "只有进行中的执行能撤回无法完成。");
            }

            if (_outputs.CannotComplete is null)
            {
                return Error.Validation(ExecutionCoreErrorCodes.ToolArgument, "本轮没有上报无法完成。");
            }

            _outputs = _outputs with { CannotComplete = null };

            return ExecutionStatus.Of(Request, _outputs, _state);
        }
    }

    /// <summary>当前执行的本轮契约状态。</summary>
    internal ExecutionStatus ReadStatus()
    {
        lock (_gate)
        {
            return ExecutionStatus.Of(Request, _outputs, _state);
        }
    }

    /// <summary>把装配结果写入执行器段：展开内容产出、校验产出方与值形状。写入后端口齐备与规则由收口判定。</summary>
    internal ErrorOr<Success> RecordExecutorOutput(ExecutionOutput output)
    {
        ErrorOr<IReadOnlyList<ExecutionOutputValue>> expanded = ExecutionResultRules.ExpandExecutor(Request, output);
        if (expanded.IsError)
        {
            return expanded.ErrorsOrEmptyList;
        }

        lock (_gate)
        {
            _outputs = _outputs with
            {
                Outputs = _outputs.Outputs.WriteTo(ExecutionOutputOrigin.Executor, expanded.Value),
            };
        }

        return Result.Success;
    }

    /// <summary>按本轮输出状态收口：无法完成记为失败并跳过齐备与规则判定；否则先要求输出端口齐备，再按最终校验判定规则。
    /// 成功时进入成功终态，最终产出由输出状态与执行请求的端口按声明序装配。</summary>
    internal void SettleOutput()
    {
        CannotCompleteReport? report;
        ExecutionOutputCache outputs;
        lock (_gate)
        {
            if (_state.IsSettled())
            {
                return;
            }

            report = _outputs.CannotComplete;
            outputs = _outputs.Outputs;
        }

        if (report is { } reported)
        {
            Settle(ExecutionState.Failed, [ExecutionFailures.CannotComplete(reported)]);

            return;
        }

        ErrorOr<Success> complete = ExecutionOutputRules.EnsureComplete(Request, outputs);
        if (complete.IsError)
        {
            MarkFailed(complete.ErrorsOrEmptyList);

            return;
        }

        ErrorOr<Success> rules = ExecutionRuleEvaluator.Evaluate(
            Request,
            outputs,
            ExecutionValidationStage.Final);
        if (rules.IsError)
        {
            MarkFailed(rules.ErrorsOrEmptyList);

            return;
        }

        MarkSucceeded();
    }

    /// <summary>进入成功终态；本轮已上报无法完成时进入失败终态，不收口为成功。</summary>
    internal void MarkSucceeded()
    {
        CannotCompleteReport? cannotComplete;
        lock (_gate)
        {
            if (_state.IsSettled())
            {
                return;
            }

            cannotComplete = _outputs.CannotComplete;
        }

        if (cannotComplete is { } report)
        {
            Settle(ExecutionState.Failed, [ExecutionFailures.CannotComplete(report)]);

            return;
        }

        Settle(ExecutionState.Succeeded, []);
    }

    /// <summary>进入失败终态并记下失败原因，错误码与元数据随原因保留。</summary>
    public void MarkFailed(IEnumerable<Error> errors) =>
        Settle(ExecutionState.Failed, [.. errors.Select(ExecutionFailures.From)]);

    /// <summary>请求中断本次执行，进行中的一轮请求随之结束。</summary>
    internal void Interrupt(string reason = "已中断。")
    {
        lock (_gate)
        {
            if (_state.IsSettled())
            {
                return;
            }

            _interruptReason = reason;
            _cancellation.Cancel();
        }
    }

    /// <summary>直接记为已中断，用于未进入执行的排队项与退出时的丢弃项。</summary>
    internal void MarkInterrupted(string? reason = null)
    {
        string text;
        lock (_gate)
        {
            text = reason ?? _interruptReason;
            _interruptReason = text;
        }

        Settle(ExecutionState.Interrupted, [ExecutionFailures.Interrupted(text)]);
    }

    /// <summary>本次请求未开始或正常结束但没交回要求的内容，降级为失败。</summary>
    internal void MarkUncollected(string reason)
    {
        lock (_gate)
        {
            if (_state == ExecutionState.Succeeded)
            {
                _state = ExecutionState.Failed;
                _failures.Add(ExecutionFailures.Uncollected(reason));

                return;
            }

            if (_state != ExecutionState.Queued)
            {
                return;
            }
        }

        Settle(ExecutionState.Failed, [ExecutionFailures.Uncollected(reason)]);
    }

    /// <inheritdoc/>
    public ExecutionSnapshot Snapshot()
    {
        ExecutionState state;
        string progress;
        DateTimeOffset? startedAt;
        DateTimeOffset? finishedAt;
        ExecutionFailure[] failures;
        ExecutionUsage usage;
        IExecutionUsageSource? usageReader;
        ExecutionRestoreState? restoreData;
        ExecutionOutputState outputs;
        ExecutionReport report;
        ExecutionId? continuedFrom;
        lock (_gate)
        {
            state = _state;
            progress = _progress;
            startedAt = _startedAt;
            finishedAt = _finishedAt;
            failures = [.. _failures];
            usage = _usage;
            usageReader = _usageReader;
            restoreData = _restoreData;
            outputs = _outputs;
            report = _report;
            continuedFrom = _continuedFrom;
        }

        usage = usageReader?.Usage ?? usage;

        return new ExecutionSnapshot(
            Id, Request, state, progress, CreatedAt, startedAt, finishedAt, failures,
            usage, restoreData, outputs, report, continuedFrom);
    }

    /// <summary>按存档状态建立已收口的执行，未收口的执行记为已中断。</summary>
    internal static ExecutionInstance Restore(
        ExecutionId id,
        ExecutionRequest request,
        DateTimeOffset createdAt,
        ExecutionState state,
        string progress,
        DateTimeOffset? startedAt,
        DateTimeOffset? finishedAt,
        IReadOnlyList<ExecutionFailure> failures,
        ExecutionUsage usage,
        ExecutionRestoreState? restoreData,
        ExecutionOutputState outputs,
        ExecutionReport report,
        ExecutionId? continuedFrom,
        TimeProvider time)
    {
        ExecutionInstance unit = new(id, request, createdAt, time);
        bool live = state.IsLive();
        unit._state = live ? ExecutionState.Interrupted : state;
        unit._progress = progress;
        unit._startedAt = startedAt;
        unit._finishedAt = live ? time.GetUtcNow() : finishedAt;
        unit._failures.AddRange(failures);
        if (live)
        {
            unit._failures.Add(ExecutionFailures.Uncollected("进程退出前未收口。"));
        }

        unit._usage = usage;
        unit._restoreData = restoreData;
        unit._outputs = outputs;
        unit._report = report;
        unit._continuedFrom = continuedFrom;
        unit.Dispose();

        return unit;
    }

    /// <summary>更新进度。</summary>
    private void UpdateProgress(string text)
    {
        lock (_gate)
        {
            if (_state.IsSettled() || _progress == text)
            {
                return;
            }

            _progress = text;
        }

        Changed?.Invoke();
    }

    /// <summary>进入终态并记下失败原因，只认第一次。</summary>
    private void Settle(ExecutionState state, ExecutionFailure[] failures)
    {
        IProcessRecordWriter? writer;
        lock (_gate)
        {
            if (_state.IsSettled())
            {
                return;
            }

            _state = state;
            _failures.AddRange(failures);
            _finishedAt = _time.GetUtcNow();
            writer = _writer;
        }

        writer?.ProgressReported -= UpdateProgress;

        Dispose();
        Changed?.Invoke();
    }
}