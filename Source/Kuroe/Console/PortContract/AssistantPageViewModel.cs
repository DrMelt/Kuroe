using Kuroe.Console.Presentation;
using Kuroe.Kernel.TaskModel.Presentation.Contract;

namespace Kuroe.Console.PortContract;

/// <summary>助手页的运行中状态：当前会话与流式回复。历史仍由页面快照给出。</summary>
/// <param name="session">当前会话，没有会话时为空。</param>
/// <param name="assistantTitle">流式消息的区块标题。</param>
internal sealed class AssistantPageViewModel(SessionView? session, string assistantTitle)
{
    /// <summary>助手回复的标准记录格式名。</summary>
    public const string ReplyFormat = "kuroe.record.assistant.reply.v1";

    private readonly string _assistantTitle = assistantTitle;
    private bool _streaming;

    /// <summary>当前会话。</summary>
    public SessionView? Session { get; } = session;

    /// <summary>流式消息开始。</summary>
    public event Action<ChatMessage>? StreamStarted;

    /// <summary>流式消息到达一段增量。</summary>
    public event Action<string>? StreamAppended;

    /// <summary>流式消息结束。</summary>
    public event Action? StreamEnded;

    /// <summary>接收一条记录变化。只有回复格式进入助手页。</summary>
    public void AppendStream(ProcessRecordChange change)
    {
        if (change.Entry.Format != ReplyFormat)
        {
            return;
        }

        if (!_streaming)
        {
            _streaming = true;
            StreamStarted?.Invoke(new ChatMessage(
                [new PageLine(_assistantTitle, Tone.Section)],
                FromUser: false));
        }

        if (change.Delta.Length > 0)
        {
            StreamAppended?.Invoke(change.Delta);
        }
    }

    /// <summary>结束当前流式消息。</summary>
    public void EndStream()
    {
        if (!_streaming)
        {
            return;
        }

        _streaming = false;
        StreamEnded?.Invoke();
    }
}
