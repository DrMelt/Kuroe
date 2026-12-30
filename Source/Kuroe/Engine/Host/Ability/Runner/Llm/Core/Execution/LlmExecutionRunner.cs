using ErrorOr;
using Kuroe.Host.Ability.Runner.Llm.SessionState;
using Kuroe.Kernel.Execution.Contract;
using Kuroe.Kernel.Execution.Contract.Data;
using Kuroe.Kernel.Execution.Contract.Identity;
using Kuroe.Kernel.Execution.Contract.PortContract;
using Kuroe.Kernel.Execution.Contract.Request;
using Kuroe.Kernel.Execution.Contract.Runtime;
using Kuroe.Host.Ability.Runner.Llm.Usage;
using Kuroe.Kernel.Execution.Contract.Report;

namespace Kuroe.Host.Ability.Runner.Llm.Execution;

/// <summary>一次执行的运行器：按上下文装配 MAF 会话并持有本次执行的过程记录。
/// 工具调用由 MAF 在同一会话内完成，产出契约未满足时补发要求再请求。</summary>
internal sealed class LlmExecutionRunner(
    SessionFactory sessions,
    IExecutionRequestEntry requests,
    LlmExecutionParameters parameters,
    LlmAgentSessionPayload? restored = null) : IExecutionRunner
{
    /// <summary>补发要求的上限，用尽仍未交回按收口失败处理。</summary>
    private const int ReminderLimit = 2;

    private readonly SessionFactory _sessions = sessions;
    private readonly ContractReminder _reminder = new(requests);
    private readonly IExecutionRequestEntry _requests = requests;
    private readonly LlmExecutionParameters _parameters = parameters;
    private readonly LlmAgentSessionPayload? _restored = restored;
    private readonly ExecutionDataSource _data = new(LlmExecutionReports.Executor);
    private volatile IConversation? _session;
    private volatile ExecutionPayload? _restoreData;

    /// <summary>本次执行的会话用量与最近一次请求的上下文，运行中可读，执行结束后为最终值。</summary>
    public ExecutionUsage Usage => _session?.Usage ?? ExecutionUsage.None;

    /// <inheritdoc/>
    public ExecutorIdentity Executor => _data.Executor;

    /// <inheritdoc/>
    public ExecutionData Data => _data.Data.Put(LlmExecutionDataCodec.Encode(Usage));

    /// <inheritdoc/>
    public event Action? DataChanged
    {
        add => _data.DataChanged += value;
        remove => _data.DataChanged -= value;
    }

    /// <summary>执行一次 Llm 请求，按产出契约补发要求。恢复载荷存在时从上次中断处继续，会话种子存在时接续上一轮历史。</summary>
    public async Task<ErrorOr<ExecutionOutput>> ExecuteAsync(
        CancellationToken cancellationToken)
    {
        LlmAgentSessionPayload? seeded = null;
        if (_restored is null
            && _parameters.ConversationSeed is { } seedData
            && seedData.Find(AgentSessionCodec.Format) is { } seed)
        {
            try
            {
                seeded = AgentSessionCodec.Decode(seed);
                if (seeded.Model != _parameters.Model)
                {
                    return Failure(
                        LlmErrorCodes.Session,
                        $"会话种子属于模型 {seeded.Model}，当前执行使用 {_parameters.Model ?? "未声明模型"}。");
                }
            }
            catch (Exception ex)
            {
                return Failure(LlmErrorCodes.Session, $"会话种子不可读：{ex.Message}");
            }
        }

        ErrorOr<IConversation> created = await _sessions.ForExecutionAsync(
            _requests,
            _parameters,
            _restored,
            seeded,
            cancellationToken).ConfigureAwait(false);

        if (created.IsError)
        {
            return Failure(created.ErrorsOrEmptyList);
        }

        IConversation session = created.Value;
        _session = session;
        if (_restored is not null)
        {
            _requests.AppendEntry(LlmRecordFormats.Restore, "恢复", "从上次中断处恢复。", string.Empty);
        }

        try
        {
            Publish(ExecutionReportPhase.Started, resumable: false, detail: null);

            ErrorOr<Success> reply = await AskWithReminders(
                text => session.AskAsync(text, cancellationToken),
                session.IsRestored ? null : _parameters.Instruction(),
                _reminder.Text);

            if (reply.IsError)
            {
                await CaptureInterruptedRound(session).ConfigureAwait(false);

                return Failure(reply.ErrorsOrEmptyList);
            }

            await CaptureRestoreData(session, CancellationToken.None).ConfigureAwait(false);
            Publish(ExecutionReportPhase.Succeeded, _restoreData is not null, detail: null);

            return ExecutionOutput.FromPorts(Outputs());
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            await CaptureInterruptedRound(session).ConfigureAwait(false);
            Publish(ExecutionReportPhase.Interrupted, _restoreData is not null, detail: "执行被中断。");

            throw;
        }
        catch (Exception)
        {
            await CaptureInterruptedRound(session).ConfigureAwait(false);
            Publish(ExecutionReportPhase.Failed, _restoreData is not null, detail: "执行失败。");

            throw;
        }
        finally
        {
            await DisposeAsync(session).ConfigureAwait(false);
        }
    }

    /// <summary>执行结束后释放会话占有的资源，忽略释放上的异常，避免覆盖原本的执行结局。</summary>
    private static async ValueTask DisposeAsync(IConversation session)
    {
        try
        {
            await session.DisposeAsync().ConfigureAwait(false);
        }
        catch (Exception)
        {
            // 释放失败不影响执行结果。
        }
    }

    /// <summary>按上下文输入生成执行器 Context 输出，内容段保留来源。执行器端口逐个产出，没有上下文输入时给出空文本而不是省略端口。</summary>
    private List<ExecutionOutputValue> Outputs()
    {
        ExecutionRequest request = _requests.Request;
        List<ExecutionOutputValue> outputs = [];
        foreach (ExecutionOutputPort port in request.OutputPorts.Where(port =>
            port.Origin == ExecutionOutputOrigin.Executor
            && port.Kind == ExecutionPortKind.Context))
        {
            List<ExecutionValuePart> parts = [];
            foreach (ExecutionInputValue input in request.Inputs
                .Where(input => _parameters.ContextInputs.Contains(input.Port)))
            {
                if (input.Parts.Count > 0)
                {
                    parts.AddRange(input.Parts);
                }
                else if (input.Text.Length > 0)
                {
                    parts.Add(new ExecutionValuePart(input.Text, input.Source, input.SourceKey));
                }
            }

            string text = string.Join("\n\n", parts.Select(part => part.Text).Where(value => value.Length > 0));
            outputs.Add(new ExecutionOutputValue(port.Name, text)
            {
                Parts = parts,
            });
        }

        return outputs;
    }

    /// <summary>按会话当前状态留下恢复载荷；历史不能继续时丢弃尚未收口的一轮并通知。</summary>
    private async Task CaptureInterruptedRound(IConversation session)
    {
        if (!await CaptureRestoreData(session, CancellationToken.None).ConfigureAwait(false))
        {
            session.DiscardRound();

            return;
        }
    }

    /// <summary>按会话当前状态记下恢复载荷，返回是否得到可继续的历史。</summary>
    private async Task<bool> CaptureRestoreData(IConversation session, CancellationToken cancellationToken)
    {
        try
        {
            LlmAgentSessionPayload? state = await session
                .CreateRestoreDataAsync(cancellationToken)
                .ConfigureAwait(false);

            _restoreData = state is null ? null : AgentSessionCodec.Encode(state);
            if (_restoreData is { } restore)
            {
                _data.Put(restore);
            }
            else
            {
                _data.Remove(AgentSessionCodec.Format);
            }

            return state is not null;
        }
        catch (Exception)
        {
            _restoreData = null;
            _data.Remove(AgentSessionCodec.Format);

            return false;
        }
    }

    /// <summary>记下失败原因与报告，给出失败的执行结果。</summary>
    private ErrorOr<ExecutionOutput> Failure(string code, string message)
    {
        Publish(ExecutionReportPhase.Failed, _restoreData is not null, message);

        return Error.Failure(code, message);
    }

    /// <summary>把多条错误记为失败报告并给出失败的执行结果。</summary>
    private ErrorOr<ExecutionOutput> Failure(List<Error> errors)
    {
        string message = errors.Count > 0 ? errors[0].Description : "执行失败。";
        Publish(ExecutionReportPhase.Failed, _restoreData is not null, message);

        return errors;
    }

    /// <summary>写出当前报告载荷，数据变化经执行变更通知转给订阅者。</summary>
    private void Publish(ExecutionReportPhase phase, bool resumable, string? detail)
    {
        ExecutionStatus status = _requests.ReadStatus();

        _data.Put(LlmExecutionReportCodec.Encode(new LlmExecutionReportPayload(
            phase,
            _parameters.Model,
            _session?.ToolCount ?? _parameters.Tools.Count,
            _parameters.SystemPromptText() is not null,
            ContractPorts(),
            [.. status.OutstandingOutputs.Select(port => port.Value)],
            resumable,
            detail)));
    }

    /// <summary>本轮契约要求的输出端口名，按声明顺序。</summary>
    private IReadOnlyList<string> ContractPorts() =>
        [.. _requests.Request.OutputPorts
            .Where(port => port.Origin == ExecutionOutputOrigin.Contract)
            .Select(port => port.Name.Value)];

    /// <summary>先发本轮指令，随后按产出契约在同一会话里补发要求，最多补发 ReminderLimit 次。</summary>
    internal static async Task<ErrorOr<Success>> AskWithReminders(
        Func<string?, Task<ErrorOr<Success>>> ask,
        string? instruction,
        Func<string?> reminder)
    {
        ErrorOr<Success> reply = await ask(instruction);
        for (int sent = 0; sent < ReminderLimit && !reply.IsError; sent++)
        {
            if (reminder() is not { } text)
            {
                break;
            }

            reply = await ask(text);
        }

        return reply;
    }
}