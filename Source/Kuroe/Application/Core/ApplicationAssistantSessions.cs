using ErrorOr;
using Kuroe.Application.Contract;
using Kuroe.Application.Model;
using Kuroe.Host.Ability.Tool.Surface.Contract.PathModel;
using Kuroe.Host.Assistant.Dialogue;
using CoreRecordChange = Kuroe.Kernel.TaskModel.Presentation.Contract.ProcessRecordChange;

namespace Kuroe.Application;

/// <summary>助手会话端口的实现：只转交宿主既有的会话能力。</summary>
internal sealed class ApplicationAssistantSessions : IAssistantSessions, IDisposable
{
    private readonly DialogueHost _dialogue;
    private readonly DialogueStreamTracker _streams = new();

    /// <summary>以宿主对话装配助手会话端口，并接上记录与输入事件。</summary>
    public ApplicationAssistantSessions(DialogueHost dialogue)
    {
        _dialogue = dialogue;
        _dialogue.RecordChanged += OnRecordChanged;
        _dialogue.InputSubmitted += OnInputSubmitted;
    }

    /// <inheritdoc/>
    public SessionView? Active => _dialogue.Active is { } active ? View(active) : null;

    /// <inheritdoc/>
    public IReadOnlyList<SessionView> All() => [.. _dialogue.Sessions.Select(View)];

    /// <inheritdoc/>
    public IReadOnlyList<SessionModeView> Modes =>
        [.. DialogueMode.All.Select(mode => new SessionModeView(mode.Key, mode.DisplayName))];

    /// <inheritdoc/>
    public ErrorOr<SessionView> Create()
    {
        ErrorOr<DialogueSessionInfo> created = _dialogue.Create();

        return created.IsError ? created.ErrorsOrEmptyList : View(created.Value);
    }

    /// <inheritdoc/>
    public ErrorOr<Success> SwitchSession(TaskId id) => _dialogue.Select(new Kernel.TaskModel.Contract.TaskId(id.Value));

    /// <inheritdoc/>
    public ErrorOr<Success> ChangeMode(TaskId id, string modeKey)
    {
        ErrorOr<DialogueMode> mode = ResolveMode(modeKey);

        return mode.IsError
            ? mode.ErrorsOrEmptyList
            : _dialogue.SelectMode(new Kernel.TaskModel.Contract.TaskId(id.Value), mode.Value);
    }

    /// <inheritdoc/>
    public ErrorOr<Success> ChangeTools(TaskId id, string tools)
    {
        ErrorOr<IReadOnlyList<ToolPath>> parsed = DialogueTools.Parse(tools);

        return parsed.IsError
            ? parsed.ErrorsOrEmptyList
            : _dialogue.SelectTools(new Kernel.TaskModel.Contract.TaskId(id.Value), parsed.Value);
    }

    /// <summary>按模式键取模式：必须是可切换的模式，未知键返回错误而不回退默认模式。</summary>
    public static ErrorOr<DialogueMode> ResolveMode(string modeKey) =>
        DialogueMode.All.FirstOrDefault(mode => string.Equals(mode.Key, modeKey, StringComparison.OrdinalIgnoreCase))
        is { } mode
            ? mode
            : [Error.Validation(DialogueErrorCodes.Mode, $"没有会话模式 {modeKey}。")];

    /// <inheritdoc/>
    public ErrorOr<Success> Rename(TaskId id, string title) =>
        _dialogue.Rename(new Kernel.TaskModel.Contract.TaskId(id.Value), title);

    /// <inheritdoc/>
    public async Task<ErrorOr<DialogueHistoryView>> HistoryAsync(TaskId id)
    {
        ErrorOr<DialogueHistory> read = await _dialogue
            .ReadHistoryAsync(new Kernel.TaskModel.Contract.TaskId(id.Value))
            .ConfigureAwait(false);

        return read.IsError ? read.ErrorsOrEmptyList : AssistantHistory.View(read.Value);
    }

    /// <inheritdoc/>
    public Task<ErrorOr<Success>> Send(TaskId id, string input)
    {
        try
        {
            return Task.FromResult(_dialogue.Send(new Kernel.TaskModel.Contract.TaskId(id.Value), input));
        }
        catch (Exception exception)
        {
            return Task.FromException<ErrorOr<Success>>(exception);
        }
    }

    /// <inheritdoc/>
    public Task<ErrorOr<Success>> DeleteAsync(TaskId id) =>
        _dialogue.DeleteAsync(new Kernel.TaskModel.Contract.TaskId(id.Value));

    /// <inheritdoc/>
    public event Action<DialogueStreamUpdate>? StreamChanged;

    /// <summary>解除对宿主记录与输入事件的订阅。</summary>
    public void Dispose()
    {
        _dialogue.RecordChanged -= OnRecordChanged;
        _dialogue.InputSubmitted -= OnInputSubmitted;
    }

    /// <summary>把单条记录变化转成中性流式更新，不保留连续思考的跨条目状态。</summary>
    /// <param name="change">任务记录变化。</param>
    internal static DialogueStreamUpdate? StreamUpdate(CoreRecordChange change) =>
        new DialogueStreamTracker().Update(change);

    private void OnRecordChanged(CoreRecordChange change)
    {
        if (_streams.Update(change) is { } update)
        {
            StreamChanged?.Invoke(update);
        }
    }

    private void OnInputSubmitted(DialogueTurnInput input) =>
        StreamChanged?.Invoke(new DialogueStreamUpdate.Input(SnapshotMapper.TaskId(input.Session), input.Input));

    private static SessionView View(DialogueSessionInfo session) =>
        new(
            SnapshotMapper.TaskId(session.Id),
            session.Title,
            session.Model,
            session.Language,
            session.Mode.Key,
            session.Mode.DisplayName,
            DialogueTools.Format(session.Tools),
            ViewStates.Of(session.State),
            session.Busy,
            session.Rounds,
            session.CreatedAt,
            session.LastActivityAt);
}
