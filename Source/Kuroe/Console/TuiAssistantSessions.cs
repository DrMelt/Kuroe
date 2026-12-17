using ErrorOr;
using Kuroe.Console.PortContract;
using Kuroe.Host.Assistant.Dialogue;
using Kuroe.Kernel.Execution.Contract.Conversation;
using Kuroe.Kernel.Execution.Contract.State;
using Kuroe.Kernel.TaskModel.Presentation.Contract;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Console;

/// <summary>内置助手会话端口的实现：新建、选择、切换模式、改名、读历史、发送与删除都委托宿主既有的会话宿主。
/// 只在会话装配处接线，页面与路由只经端口使用。读历史与删除在界面线程同步等待宿主完成，等待发生在
/// 线程池上，界面线程的同步上下文不会与宿主的异步续体互相等待；异常折成错误集合，不终止界面。
/// 会话忙碌与模型未选择的判定仍由宿主给出。</summary>
/// <param name="dialogue">宿主的会话宿主。</param>
internal sealed class TuiAssistantSessions(DialogueHost dialogue) : IAssistantSessions
{
    /// <inheritdoc/>
    public SessionView? Active => dialogue.Active is { } active ? View(active) : null;

    /// <inheritdoc/>
    public IReadOnlyList<SessionView> All() => [.. dialogue.Sessions.Select(View)];

    /// <inheritdoc/>
    public IReadOnlyList<SessionModeView> Modes =>
        [.. DialogueMode.All.Select(mode => new SessionModeView(mode.Key, mode.DisplayName))];

    /// <inheritdoc/>
    public ErrorOr<SessionView> Create()
    {
        ErrorOr<DialogueSessionInfo> created = dialogue.Create();

        return created.IsError ? created.ErrorsOrEmptyList : View(created.Value);
    }

    /// <inheritdoc/>
    public ErrorOr<Success> Select(TaskId id) => dialogue.Select(id);

    /// <inheritdoc/>
    public ErrorOr<Success> SelectMode(TaskId id, string modeKey) =>
        dialogue.SelectMode(id, DialogueMode.Parse(modeKey));

    /// <inheritdoc/>
    public ErrorOr<Success> Rename(TaskId id, string title) => dialogue.Rename(id, title);

    /// <inheritdoc/>
    public ErrorOr<DialogueHistoryView> History(TaskId id)
    {
        ErrorOr<DialogueHistory> read = Blocking(() => dialogue.ReadHistoryAsync(id));

        return read.IsError ? read.ErrorsOrEmptyList : View(read.Value);
    }

    /// <inheritdoc/>
    public Task<ErrorOr<Success>> Send(TaskId id, string input) => dialogue.SendAsync(id, input);

    /// <inheritdoc/>
    public ErrorOr<Success> Delete(TaskId id) => Blocking(() => dialogue.DeleteAsync(id));

    /// <inheritdoc/>
    public event Action<ProcessRecordChange>? RecordChanged
    {
        add => dialogue.RecordChanged += value;
        remove => dialogue.RecordChanged -= value;
    }

    /// <summary>在线程池上等宿主完成一件异步动作，界面线程的同步上下文不参与等待；异常折成错误集合。</summary>
    /// <typeparam name="T">动作成功时的结果类型。</typeparam>
    /// <param name="action">要执行的异步动作。</param>
    private static ErrorOr<T> Blocking<T>(Func<Task<ErrorOr<T>>> action)
    {
        try
        {
            return Task.Run(action).GetAwaiter().GetResult();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return [Error.Failure(TuiErrorCodes.Internal, ex.Message)];
        }
    }

    /// <summary>会话摘要转视图。</summary>
    private static SessionView View(DialogueSessionInfo session) =>
        new(
            session.Id,
            session.Title,
            session.Model,
            session.Language,
            session.Mode.Key,
            session.Mode.DisplayName,
            session.State,
            session.Busy,
            session.Rounds,
            session.CreatedAt,
            session.LastActivityAt);

    /// <summary>会话历史转视图：只取用户与助手两方的文本，其后的执行作为尾部。</summary>
    private static DialogueHistoryView View(DialogueHistory history) =>
        new(
            [.. history.Conversation.Messages.Select(Message).OfType<DialogueMessageView>()],
            [.. history.Tail.Select(Tail)],
            history.Errors);

    /// <summary>一条消息：只保留用户与助手的文本段，角色不在两方之内或没有文本时为空。</summary>
    private static DialogueMessageView? Message(ExecutionMessage message)
    {
        if (message.Role is not (ExecutionMessageRole.User or ExecutionMessageRole.Assistant))
        {
            return null;
        }

        string text = string.Concat(message.Parts
            .Where(part => part.Kind == ExecutionContentKind.Text)
            .Select(part => part.Text));

        return text.Length == 0
            ? null
            : new DialogueMessageView(message.Role == ExecutionMessageRole.User, text);
    }

    /// <summary>一段尾部执行：输入取第一个输入取值的文本，失败原因原样转交。</summary>
    private static DialogueTailView Tail(ExecutionSnapshot execution) =>
        new(
            execution.Request.Inputs.Count > 0 ? execution.Request.Inputs[0].Text : string.Empty,
            execution.State,
            [.. execution.Failures.Select(failure => failure.Message)]);
}