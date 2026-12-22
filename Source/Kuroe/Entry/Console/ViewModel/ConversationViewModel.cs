using Kuroe.Presentation.Contract;
using Kuroe.Application.Contract;
using Kuroe.Presentation;

namespace Kuroe.Console.ViewModel;

/// <summary>会话页的运行态：当前会话快照、消息流状态与流式消息生命周期。
/// 由界面外壳长期持有，页面刷新只更新快照；流式增量经中性更新进入消息流。
/// 同一会话刷新保留展开与选中状态，流式期间刷新保留正在输出的消息，切换会话时切换消息流标识。</summary>
/// <param name="streamingMessage">流式消息在开始时给出，决定角色标题。</param>
internal sealed class ConversationViewModel(Func<ChatMessage> streamingMessage)
{
    private bool _streaming;
    private bool _streamingMessage;

    /// <summary>当前会话标识，没有会话时为空。</summary>
    public string Key { get; private set; } = string.Empty;

    /// <summary>主区标题。</summary>
    public string Title { get; private set; } = PageNames.Assistant;

    /// <summary>主区顶部信息行。</summary>
    public IReadOnlyList<PageLine> Header { get; private set; } = [];

    /// <summary>左侧会话项。</summary>
    public IReadOnlyList<PageEntry> Sessions { get; private set; } = [];

    /// <summary>底部输入栏状态。</summary>
    public ChatComposer Composer { get; private set; } = new(
        CommandLabels.Send,
        AssistantLines.ComposerHint,
        Enabled: false,
        AssistantLines.ComposerNoSession,
        PageCommand.SendMessage);

    /// <summary>消息流状态。</summary>
    public TranscriptViewModel Transcript { get; } = new();

    /// <summary>用一页会话快照更新运行态。</summary>
    /// <param name="chat">对话工作区快照。</param>
    public void Show(PageChat chat)
    {
        bool sameConversation = string.Equals(Key, chat.Key, StringComparison.Ordinal);
        Key = chat.Key;
        Title = chat.Title;
        Header = chat.Header;
        Sessions = chat.Sessions;
        Composer = chat.Composer;
        bool keepStreaming = sameConversation && _streaming && !chat.Composer.Enabled;
        if (!keepStreaming)
        {
            _streaming = false;
            _streamingMessage = false;
        }

        IReadOnlyList<ChatMessage> messages = keepStreaming
            ? [.. chat.Messages.Where(message => !message.Live)]
            : chat.Messages;
        Transcript.Show(messages, chat.Key, keepStreaming);
    }

    /// <summary>把一条流式更新应用到当前会话；当前没有会话时接受首条输入给出的新会话标识，属于其它会话的更新忽略。</summary>
    /// <param name="update">流式更新。</param>
    public void ApplyStream(DialogueStreamUpdate update)
    {
        bool acceptsNewSession = Key.Length == 0
            && update is DialogueStreamUpdate.Input { Text.Length: > 0 };
        if (!string.Equals(update.Session.Value, Key, StringComparison.Ordinal) && !acceptsNewSession)
        {
            return;
        }

        if (acceptsNewSession)
        {
            Key = update.Session.Value;
            Transcript.AdoptConversationKey(Key);
        }

        switch (update)
        {
            case DialogueStreamUpdate.Input input:
                if (input.Text.Length == 0)
                {
                    return;
                }

                _streaming = true;
                _streamingMessage = false;
                Transcript.BeginInput(AssistantLines.UserMessage(input.Text));

                break;

            case DialogueStreamUpdate.Reply reply:
                if (reply.Delta.Length == 0)
                {
                    return;
                }

                EnsureStream();
                Transcript.AppendReply(reply.Delta);

                break;

            case DialogueStreamUpdate.Block block:
                EnsureStream();
                Transcript.UpsertBlock(BlockOf(block));

                break;
        }
    }

    /// <summary>中性流式块转展示块：思考与工具各有头部文案与默认折叠，正文保留完整原文。</summary>
    private static ChatPart.Block BlockOf(DialogueStreamUpdate.Block block) => block.Kind switch
    {
        "reasoning" => AssistantLines.ReasoningBlock(block.Key, block.Text),
        "tool" => AssistantLines.ToolBlock(block.Key, block.Text, block.Level),
        _ => new ChatPart.Block(block.Key, block.Kind, Tone.Normal, block.Text, Tone.Normal, Expanded: false),
    };

    /// <summary>结束当前流式消息，把剩余文本一次显示。</summary>
    public void EndStream()
    {
        _streaming = false;
        _streamingMessage = false;
        Transcript.EndStream();
    }

    private void EnsureStream()
    {
        if (_streamingMessage)
        {
            return;
        }

        _streaming = true;
        _streamingMessage = true;
        Transcript.BeginStream(streamingMessage());
    }
}
