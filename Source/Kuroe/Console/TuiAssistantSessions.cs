using ErrorOr;
using Kuroe.Console.PortContract;
using Kuroe.Console.Presentation;
using Kuroe.Host.Ability.Runner.Llm;
using Kuroe.Host.Assistant.Dialogue;
using Kuroe.Host.Ability.Runner.Llm.Conversation;
using Kuroe.Kernel.Execution.Contract.State;
using Kuroe.Kernel.TaskModel.Presentation.Contract;
using Kuroe.Kernel.TaskModel.Contract;

namespace Kuroe.Console;

/// <summary>内置助手会话端口的实现：新建、选择、切换模式、改名、读历史、发送与删除都委托宿主既有的会话宿主。
/// 只在会话装配处接线，页面与路由只经端口使用。读历史与删除在界面线程同步等待宿主完成，等待发生在
/// 线程池上，界面线程的同步上下文不会与宿主的异步续体互相等待；异常折成错误集合，不终止界面。
/// 会话忙碌与模型未选择的判定仍由宿主给出。</summary>
internal sealed class TuiAssistantSessions : IAssistantSessions
{
    private readonly DialogueHost _dialogue;

    /// <summary>按宿主的会话宿主建立端口，并订阅任务记录变化转成中性流式更新。</summary>
    /// <param name="dialogue">宿主的会话宿主。</param>
    public TuiAssistantSessions(DialogueHost dialogue)
    {
        _dialogue = dialogue;
        _dialogue.RecordChanged += OnRecordChanged;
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
    public ErrorOr<Success> Select(TaskId id) => _dialogue.Select(id);

    /// <inheritdoc/>
    public ErrorOr<Success> SelectMode(TaskId id, string modeKey) =>
        _dialogue.SelectMode(id, DialogueMode.Parse(modeKey));

    /// <inheritdoc/>
    public ErrorOr<Success> Rename(TaskId id, string title) => _dialogue.Rename(id, title);

    /// <inheritdoc/>
    public ErrorOr<DialogueHistoryView> History(TaskId id)
    {
        ErrorOr<DialogueHistory> read = Blocking(() => _dialogue.ReadHistoryAsync(id));

        return read.IsError ? read.ErrorsOrEmptyList : View(read.Value);
    }

    /// <inheritdoc/>
    public Task<ErrorOr<Success>> Send(TaskId id, string input) => _dialogue.SendAsync(id, input);

    /// <inheritdoc/>
    public ErrorOr<Success> Delete(TaskId id) => Blocking(() => _dialogue.DeleteAsync(id));

    /// <inheritdoc/>
    public event Action<DialogueStreamUpdate>? StreamChanged;

    /// <summary>把任务记录变化转成中性的会话流式更新：只识别回复、思考与工具调用，其余格式与空内容不进入消息流。</summary>
    /// <param name="change">任务记录变化。</param>
    internal static DialogueStreamUpdate? StreamUpdate(ProcessRecordChange change)
    {
        if (change.Entry.Format == LlmRecordFormats.Reply)
        {
            return change.Delta.Length == 0
                ? null
                : new DialogueStreamUpdate.Reply(change.Task, change.Delta);
        }

        if (change.Entry.Format == LlmRecordFormats.Reasoning)
        {
            return change.Entry.Text.Length == 0
                ? null
                : new DialogueStreamUpdate.Block(
                    change.Task,
                    AssistantLines.ReasoningBlock($"stream:reasoning:{change.Index}", change.Entry.Text));
        }

        if (change.Entry.Format == LlmRecordFormats.Tool && change.Added)
        {
            return change.Entry.Text.Length == 0
                ? null
                : new DialogueStreamUpdate.Block(
                    change.Task,
                    AssistantLines.ToolBlock($"stream:tool:{change.Index}", change.Entry.Text, change.Entry.Level));
        }

        return null;
    }

    private void OnRecordChanged(ProcessRecordChange change)
    {
        if (StreamUpdate(change) is { } update)
        {
            StreamChanged?.Invoke(update);
        }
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

    /// <summary>会话历史转视图：保留用户与助手两方的文本、思考与工具内容，其后的执行作为尾部。</summary>
    private static DialogueHistoryView View(DialogueHistory history) =>
        new(
            Messages(history.Conversation),
            [.. history.Tail.Select(Tail)],
            history.Errors);

    /// <summary>会话消息转视图：工具角色的工具结果归并到上一条助手消息，按调用标识与工具调用配对；
    /// 用户与助手之外的消息与没有可展示内容的段落过。</summary>
    internal static List<DialogueMessageView> Messages(LlmConversation conversation)
    {
        List<(bool FromUser, List<LlmContentPart> Parts)> messages = [];
        foreach (LlmMessage message in conversation.Messages)
        {
            List<LlmContentPart> parts = VisibleParts(message.Parts);
            if (message.Role == LlmMessageRole.User)
            {
                if (parts.Count > 0)
                {
                    messages.Add((true, parts));
                }

                continue;
            }

            if (message.Role == LlmMessageRole.Assistant)
            {
                if (parts.Count > 0)
                {
                    messages.Add((false, parts));
                }

                continue;
            }

            if (message.Role == LlmMessageRole.Tool && parts.Count > 0)
            {
                if (messages.Count > 0 && !messages[^1].FromUser)
                {
                    messages[^1].Parts.AddRange(parts);
                }
                else
                {
                    messages.Add((false, parts));
                }
            }
        }

        return [.. messages.Select(message => new DialogueMessageView(message.FromUser, PartsOf(message.Parts)))];
    }

    /// <summary>一条 Llm 消息里可展示的内容段，空白文本与思考不进入视图。</summary>
    private static List<LlmContentPart> VisibleParts(IReadOnlyList<LlmContentPart> parts)
    {
        List<LlmContentPart> visible = [];
        foreach (LlmContentPart part in parts)
        {
            if (part is LlmContentPart.Text { Content.Length: > 0 }
                or LlmContentPart.Reasoning { Content.Length: > 0 }
                or LlmContentPart.ToolCall
                or LlmContentPart.ToolResult)
            {
                visible.Add(part);
            }
        }

        return visible;
    }

    /// <summary>把合并后的内容段转视图：同一调用标识的工具结果按顺序合并后并入对应工具调用，未配对的结果单独保留。</summary>
    private static List<DialoguePartView> PartsOf(IReadOnlyList<LlmContentPart> parts)
    {
        Dictionary<string, string> results = new(StringComparer.Ordinal);
        HashSet<string> calls = new(StringComparer.Ordinal);
        foreach (LlmContentPart part in parts)
        {
            if (part is LlmContentPart.ToolCall call && call.CallId.Value.Length > 0)
            {
                calls.Add(call.CallId.Value);
            }
            else if (part is LlmContentPart.ToolResult result && result.CallId.Value.Length > 0)
            {
                results[result.CallId.Value] = results.TryGetValue(result.CallId.Value, out string? existing)
                    ? $"{existing}\n{result.Content}"
                    : result.Content;
            }
        }

        List<DialoguePartView> views = [];
        foreach (LlmContentPart part in parts)
        {
            switch (part)
            {
                case LlmContentPart.Text text:
                    views.Add(new DialoguePartView.Text(text.Content));
                    break;

                case LlmContentPart.Reasoning reasoning:
                    views.Add(new DialoguePartView.Reasoning(reasoning.Content));
                    break;

                case LlmContentPart.ToolCall call:
                    string paired = string.Empty;
                    if (call.CallId.Value.Length > 0)
                    {
                        results.Remove(call.CallId.Value, out string? found);
                        paired = found ?? string.Empty;
                    }

                    views.Add(new DialoguePartView.ToolCall(call.Name.Value, call.Arguments, paired));
                    break;

                case LlmContentPart.ToolResult result:
                    if (result.CallId.Value.Length > 0 && calls.Contains(result.CallId.Value))
                    {
                        break;
                    }

                    views.Add(new DialoguePartView.ToolResult(result.Content));
                    break;
            }
        }

        return views;
    }

    /// <summary>一段尾部执行：输入取第一个输入取值的文本，失败原因原样转交。</summary>
    private static DialogueTailView Tail(ExecutionSnapshot execution) =>
        new(
            execution.Request.Inputs.Count > 0 ? execution.Request.Inputs[0].Text : string.Empty,
            execution.State,
            [.. execution.Failures.Select(failure => failure.Message)]);
}