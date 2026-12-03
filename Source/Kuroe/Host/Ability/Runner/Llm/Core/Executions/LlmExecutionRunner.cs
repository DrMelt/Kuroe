using ErrorOr;
using Kuroe.Host.Ability.Runner.Llm.Sessions;
using Kuroe.Kernel.Execution.Shared.Ports;
using Kuroe.Kernel.Execution.Shared.Request;
using Kuroe.Kernel.Execution.Shared.Restore;
using Kuroe.Kernel.Execution.Shared.Runtime;
using Kuroe.Kernel.Execution.Shared.Usage;

namespace Kuroe.Host.Ability.Runner.Llm.Executions;

/// <summary>一次执行的运行器：按上下文装配 MAF 会话并持有本次执行的过程记录。
/// 工具调用由 MAF 在同一会话内完成，产出契约未满足时补发要求再请求。</summary>
internal sealed class LlmExecutionRunner(
    SessionFactory sessions,
    IExecutionRequestEntry requests,
    LlmExecutionParameters parameters,
    TimeProvider time,
    LlmAgentSessionPayload? restored = null) : IExecutionRunner, IExecutionUsageSource, IExecutionRestoreDataSource
{
    /// <summary>补发要求的上限，用尽仍未交回按收口失败处理。</summary>
    private const int ReminderLimit = 2;

    private readonly SessionFactory _sessions = sessions;
    private readonly ContractReminder _reminder = new(requests);
    private readonly ProcessJournal _journal = new(time);
    private readonly IExecutionRequestEntry _requests = requests;
    private readonly LlmExecutionParameters _parameters = parameters;
    private readonly LlmAgentSessionPayload? _restored = restored;
    private volatile IConversation? _session;
    private volatile ExecutionRestoreState? _restoreData;

    /// <summary>本次执行的过程记录。</summary>
    public IProcessJournal Journal => _journal;

    /// <summary>本次执行的会话用量与最近一次请求的上下文，运行中可读，执行结束后为最终值。</summary>
    public ExecutionUsage Usage => _session?.Usage ?? ExecutionUsage.None;

    /// <summary>本次执行留下的恢复数据，不产生时为空。</summary>
    public ExecutionRestoreState? RestoreData => _restoreData;

    /// <summary>运行中恢复数据变化后触发。</summary>
    public event Action? RestoreDataChanged;

    /// <summary>执行一次 Llm 请求，按产出契约补发要求。恢复数据存在时从上次中断处继续，会话种子存在时接续上一轮历史。</summary>
    public async Task<ErrorOr<ExecutionOutput>> ExecuteAsync(
        CancellationToken cancellationToken)
    {
        LlmAgentSessionPayload? seeded = null;
        if (_restored is null && _parameters.ConversationSeed is { } seed)
        {
            try
            {
                seeded = AgentSessionCodec.Decode(seed);
                if (seeded.Model != _parameters.Model)
                {
                    return Error.Failure(
                        "Llm.Session",
                        $"会话种子属于模型 {seeded.Model}，当前执行使用 {_parameters.Model ?? "未声明模型"}。");
                }
            }
            catch (Exception ex)
            {
                return Error.Failure("Llm.Session", $"会话种子不可读：{ex.Message}");
            }
        }

        ErrorOr<IConversation> created = await _sessions.ForExecutionAsync(
            _requests,
            _parameters,
            _journal,
            _restored,
            seeded,
            cancellationToken).ConfigureAwait(false);

        if (created.IsError)
        {
            return created.ErrorsOrEmptyList;
        }

        IConversation session = created.Value;
        _session = session;
        if (_restored is not null)
        {
            _journal.AppendRestored();
        }

        try
        {
            ErrorOr<Success> reply = await AskWithReminders(
                text => session.AskAsync(text, cancellationToken),
                session.IsRestored ? null : _parameters.Instruction(),
                () => _reminder.Text());

            if (reply.IsError)
            {
                await CaptureInterruptedRound(session).ConfigureAwait(false);

                return reply.ErrorsOrEmptyList;
            }

            await CaptureRestoreData(session, CancellationToken.None).ConfigureAwait(false);

            return ExecutionOutput.FromPorts(Outputs());
        }
        catch (Exception)
        {
            await CaptureInterruptedRound(session).ConfigureAwait(false);
            throw;
        }
    }

    /// <summary>按上下文输入生成执行器 Context 输出，内容段保留来源。</summary>
    private List<ExecutionOutputValue> Outputs()
    {
        ExecutionRequest request = _requests.Request;
        if (_parameters.ContextInputs.Count == 0)
        {
            return [];
        }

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

    /// <summary>按会话当前状态留下恢复数据；历史不能继续时丢弃尚未收口的一轮并通知。</summary>
    private async Task CaptureInterruptedRound(IConversation session)
    {
        if (!await CaptureRestoreData(session, CancellationToken.None).ConfigureAwait(false))
        {
            session.DiscardRound();

            return;
        }

        RestoreDataChanged?.Invoke();
    }

    /// <summary>按会话当前状态记下恢复数据，返回是否得到可继续的历史。</summary>
    private async Task<bool> CaptureRestoreData(IConversation session, CancellationToken cancellationToken)
    {
        try
        {
            LlmAgentSessionPayload? state = await session
                .CreateRestoreDataAsync(cancellationToken)
                .ConfigureAwait(false);

            _restoreData = state is null ? null : AgentSessionCodec.Encode(state);

            return state is not null;
        }
        catch (Exception)
        {
            _restoreData = null;

            return false;
        }
    }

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