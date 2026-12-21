using System.Text;
using Kuroe.Console.PortContract;
using Kuroe.Console.Presentation;

namespace Kuroe.Console.ViewModel;

/// <summary>消息流的运行态：消息快照、流式消息、可折叠段的展开与当前块、尾部跟随状态，
/// 以及回复文本的待显示缓冲。界面只读取这份状态并在用户动作时调用对应命令；
/// 切换会话时重置展开与选中并回到尾部，同一会话刷新保留展开与选中。</summary>
internal sealed class TranscriptViewModel
{
    private const string StreamingReplyKey = "stream:reply";
    private readonly List<ChatMessage> _messages = [];
    private readonly List<ChatPart> _streamingParts = [];
    private readonly HashSet<string> _expanded = new(StringComparer.Ordinal);
    private readonly HashSet<string> _known = new(StringComparer.Ordinal);
    private readonly StringBuilder _pendingText = new();
    private string? _conversationKey;
    private string? _selectedKey;
    private ChatMessage? _pendingInput;
    private ChatMessage? _streamingMessage;
    private bool _followsTail = true;

    /// <summary>可见内容、展开集合或选中块发生变化。</summary>
    public event Action? Changed;

    /// <summary>回复文本到达增量，等待逐字显示。</summary>
    public event Action? ReplyPending;

    /// <summary>当前会话标识，没有会话时为空。</summary>
    public string? ConversationKey => _conversationKey;

    /// <summary>当前选中块头部的稳定标识，没有块时为空。</summary>
    public string? SelectedKey => _selectedKey;

    /// <summary>是否跟随尾部：新内容到达时滚到底部，用户向上滚动后保持当前位置。</summary>
    public bool FollowsTail => _followsTail;

    /// <summary>等待逐字显示的回复字符数。</summary>
    public int PendingTextLength => _pendingText.Length;

    /// <summary>当前可见的全部消息：历史快照加上当前轮输入与正在流式输出的消息。</summary>
    public IReadOnlyList<ChatMessage> Messages
    {
        get
        {
            if (_pendingInput is null && _streamingMessage is null)
            {
                return _messages;
            }

            List<ChatMessage> messages = [.. _messages];
            if (_pendingInput is not null)
            {
                messages.Add(_pendingInput);
            }

            if (_streamingMessage is { } streaming)
            {
                messages.Add(new ChatMessage(streaming.FromUser, [.. _streamingParts]));
            }

            return messages;
        }
    }

    /// <summary>当前是否存在可折叠块。</summary>
    public bool HasBlocks => BlockKeys().Count > 0;

    /// <summary>换一组消息。同一会话标识内保留展开与选中状态，流式历史替换时按块头衔接流式块的展开与选中；
    /// 会话标识变化时重置并回到尾部。</summary>
    /// <param name="messages">消息流。</param>
    /// <param name="key">会话标识，没有给出时每次都重置。</param>
    /// <param name="keepStreaming">是否保留当前流式消息与待显示文本，同一会话运行中刷新时为真。</param>
    public void Show(IReadOnlyList<ChatMessage> messages, string? key = null, bool keepStreaming = false)
    {
        bool conversationChanged = key is null
            || !string.Equals(_conversationKey, key, StringComparison.Ordinal);
        if (conversationChanged)
        {
            _conversationKey = key;
            _expanded.Clear();
            _known.Clear();
            _selectedKey = null;
            _followsTail = true;
        }

        bool preserveStreaming = keepStreaming && !conversationChanged;
        bool transferStreaming = !preserveStreaming && !conversationChanged;
        List<ChatPart.Block> replacedStreamBlocks = transferStreaming
            ? [.. _streamingParts.OfType<ChatPart.Block>()]
            : [];
        HashSet<string> replacedExpanded = transferStreaming
            ? [.. replacedStreamBlocks
                .Where(block => _expanded.Contains(block.Key))
                .Select(block => block.Key)]
            : [];
        string? replacedSelected = transferStreaming ? _selectedKey : null;
        HashSet<string> historicalKeys = transferStreaming
            ? [.. _known.Where(blockKey => !replacedStreamBlocks.Any(block =>
                string.Equals(block.Key, blockKey, StringComparison.Ordinal)))]
            : [];
        _messages.Clear();
        _messages.AddRange(messages);
        if (!preserveStreaming)
        {
            _pendingInput = null;
            _streamingMessage = null;
            _streamingParts.Clear();
            _pendingText.Clear();
        }

        List<ChatPart.Block> blocks = [.. BlockParts()];
        HashSet<string> present = [.. blocks.Select(block => block.Key)];
        _expanded.RemoveWhere(blockKey => !present.Contains(blockKey));
        _known.RemoveWhere(blockKey => !present.Contains(blockKey));
        foreach (ChatPart.Block block in blocks)
        {
            if (_known.Add(block.Key) && block.Expanded)
            {
                _expanded.Add(block.Key);
            }
        }

        if (replacedStreamBlocks.Count > 0)
        {
            TransferStreamingState(
                replacedStreamBlocks,
                [.. blocks.Where(block => !historicalKeys.Contains(block.Key))],
                replacedExpanded,
                replacedSelected);
        }

        if (_selectedKey is null || !present.Contains(_selectedKey))
        {
            _selectedKey = blocks.Count > 0 ? blocks[0].Key : null;
        }

        Changed?.Invoke();
    }

    /// <summary>接受新会话标识：当前没有会话标识时只对齐标识，不清空已有状态。</summary>
    /// <param name="key">会话标识。</param>
    public void AdoptConversationKey(string key)
    {
        if (string.IsNullOrEmpty(_conversationKey))
        {
            _conversationKey = key;
        }
    }

    /// <summary>显示当前轮的用户输入，位于流式助手消息之前。</summary>
    /// <param name="message">用户消息。</param>
    public void BeginInput(ChatMessage message)
    {
        _pendingInput = message;
        Changed?.Invoke();
    }

    /// <summary>开始一条流式消息。</summary>
    public void BeginStream(ChatMessage message)
    {
        _streamingMessage = message;
        _streamingParts.Clear();
        _streamingParts.AddRange(message.Parts);
        _pendingText.Clear();
        Changed?.Invoke();
    }

    /// <summary>追加或更新一条流式可折叠块。同一标识更新正文并保留展开状态。</summary>
    /// <param name="block">可折叠块。</param>
    public void UpsertBlock(ChatPart.Block block)
    {
        FlushPendingCore();
        int index = _streamingParts.FindIndex(part =>
            part is ChatPart.Block existing && string.Equals(existing.Key, block.Key, StringComparison.Ordinal));
        if (index >= 0)
        {
            _streamingParts[index] = block;
        }
        else
        {
            _streamingParts.Add(block);
        }

        if (_known.Add(block.Key) && block.Expanded)
        {
            _expanded.Add(block.Key);
        }

        _selectedKey ??= block.Key;
        Changed?.Invoke();
    }

    /// <summary>追加一段回复增量，先放入待显示缓冲，由逐字显示推进。</summary>
    /// <param name="delta">增量文本。</param>
    public void AppendReply(string delta)
    {
        if (delta.Length == 0)
        {
            return;
        }

        _pendingText.Append(delta);
        ReplyPending?.Invoke();
    }

    /// <summary>逐字显示待显示缓冲中的一段文本，返回是否仍有剩余。</summary>
    /// <param name="count">本次最多显示的字符数。</param>
    public bool RevealNext(int count)
    {
        if (_pendingText.Length == 0)
        {
            return false;
        }

        int take = Math.Min(Math.Max(1, count), _pendingText.Length);
        string chunk = _pendingText.ToString(0, take);
        _pendingText.Remove(0, take);
        AppendVisibleReply(chunk);
        Changed?.Invoke();

        return _pendingText.Length > 0;
    }

    /// <summary>结束流式消息，把剩余文本一次显示。</summary>
    public void EndStream() => FlushPending();

    /// <summary>某一可折叠块当前是否展开。</summary>
    /// <param name="key">块的稳定标识。</param>
    public bool IsExpanded(string key) => _expanded.Contains(key);

    /// <summary>设置是否跟随尾部。</summary>
    /// <param name="followsTail">是否跟随。</param>
    public void SetFollowsTail(bool followsTail) => _followsTail = followsTail;

    /// <summary>把当前块向上或向下移动一位。</summary>
    /// <param name="delta">移动方向与数量。</param>
    public bool MoveSelection(int delta)
    {
        List<string> keys = BlockKeys();
        if (delta == 0 || keys.Count == 0)
        {
            return false;
        }

        int current = _selectedKey is { } key ? keys.IndexOf(key) : -1;
        int next = current < 0
            ? delta > 0 ? 0 : keys.Count - 1
            : Math.Clamp(current + delta, 0, keys.Count - 1);
        if (next == current)
        {
            return false;
        }

        return Select(keys[next]);
    }

    /// <summary>选中指定块。</summary>
    /// <param name="key">块的稳定标识。</param>
    public bool Select(string key)
    {
        if (string.Equals(_selectedKey, key, StringComparison.Ordinal))
        {
            return false;
        }

        _followsTail = false;
        _selectedKey = key;
        Changed?.Invoke();

        return true;
    }

    /// <summary>展开或折叠当前选中的块。</summary>
    public bool ToggleSelected() => Toggle(_selectedKey);

    /// <summary>展开或折叠指定块。</summary>
    /// <param name="key">块的稳定标识。</param>
    public bool Toggle(string? key)
    {
        if (key is null || !BlockKeys().Contains(key))
        {
            return false;
        }

        if (!_expanded.Remove(key))
        {
            _expanded.Add(key);
        }

        _followsTail = false;
        Changed?.Invoke();

        return true;
    }

    /// <summary>折叠当前选中的块。</summary>
    public bool CollapseSelected()
    {
        if (_selectedKey is not { } key || !_expanded.Remove(key))
        {
            return false;
        }

        _followsTail = false;
        Changed?.Invoke();

        return true;
    }

    /// <summary>展开当前选中的块。</summary>
    public bool ExpandSelected()
    {
        if (_selectedKey is not { } key || !_expanded.Add(key))
        {
            return false;
        }

        _followsTail = false;
        Changed?.Invoke();

        return true;
    }

    /// <summary>把剩余待显示文本一次显示。</summary>
    public void FlushPending()
    {
        if (_pendingText.Length == 0)
        {
            return;
        }

        FlushPendingCore();
        Changed?.Invoke();
    }

    private void FlushPendingCore()
    {
        if (_pendingText.Length == 0)
        {
            return;
        }

        AppendVisibleReply(_pendingText.ToString());
        _pendingText.Clear();
    }

    private void TransferStreamingState(
        List<ChatPart.Block> streamingBlocks,
        List<ChatPart.Block> appearingBlocks,
        HashSet<string> expanded,
        string? selected)
    {
        Dictionary<string, Queue<ChatPart.Block>> candidates = new(StringComparer.Ordinal);
        foreach (ChatPart.Block block in appearingBlocks)
        {
            if (!candidates.TryGetValue(block.Header, out Queue<ChatPart.Block>? queue))
            {
                queue = new Queue<ChatPart.Block>();
                candidates.Add(block.Header, queue);
            }

            queue.Enqueue(block);
        }

        foreach (ChatPart.Block streaming in streamingBlocks)
        {
            if (!candidates.TryGetValue(streaming.Header, out Queue<ChatPart.Block>? queue)
                || !queue.TryDequeue(out ChatPart.Block? matched))
            {
                continue;
            }

            if (expanded.Contains(streaming.Key))
            {
                _expanded.Add(matched.Key);
            }

            if (string.Equals(selected, streaming.Key, StringComparison.Ordinal))
            {
                _selectedKey = matched.Key;
            }
        }
    }

    private void AppendVisibleReply(string chunk)
    {
        if (chunk.Length == 0)
        {
            return;
        }

        if (_streamingParts.Count > 0
            && _streamingParts[^1] is ChatPart.Text text
            && string.Equals(text.Key, StreamingReplyKey, StringComparison.Ordinal))
        {
            string current = text.Lines.Count > 0 ? text.Lines[0].Text : string.Empty;
            _streamingParts[^1] = new ChatPart.Text(
                StreamingReplyKey,
                [new PageLine(current + chunk, Tone.Normal)]);

            return;
        }

        _streamingParts.Add(new ChatPart.Text(
            StreamingReplyKey,
            [new PageLine(chunk, Tone.Normal)]));
    }

    private List<string> BlockKeys() =>
        [.. BlockParts().Select(block => block.Key)];

    private IEnumerable<ChatPart.Block> BlockParts() =>
        AllParts().OfType<ChatPart.Block>();

    private IEnumerable<ChatPart> AllParts()
    {
        foreach (ChatMessage message in _messages)
        {
            foreach (ChatPart part in message.Parts)
            {
                yield return part;
            }
        }

        foreach (ChatPart part in _streamingParts)
        {
            yield return part;
        }
    }
}
