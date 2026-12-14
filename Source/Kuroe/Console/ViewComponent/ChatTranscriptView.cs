using System.Text;
using Terminal.Gui.App;
using Terminal.Gui.Input;
using Terminal.Gui.Text;
using Terminal.Gui.ViewBase;
using Kuroe.Console.PortContract;
using Kuroe.Console.Presentation;
using TuiAttribute = Terminal.Gui.Drawing.Attribute;

namespace Kuroe.Console.ViewComponent;

/// <summary>消息流：用户消息右对齐，助手消息左对齐，按宽度换行，新内容自动滚到底部。
/// 文本与色调取自消息的内容行，这里只按角色归属决定对齐。</summary>
internal sealed class ChatTranscriptView : View
{
    private readonly IApplication? _application;
    private readonly StringBuilder _pendingText = new();
    private IReadOnlyList<ChatMessage> _messages = [];
    private List<TranscriptRow> _rows = [];
    private int _builtWidth = -1;
    private int _contentHeight = -1;
    private bool _stickToBottom;
    private ChatMessage? _streamingMessage;
    private string _streamingText = string.Empty;
    private object? _typewriterToken;

    public ChatTranscriptView(IApplication? application = null)
    {
        _application = application;
        CanFocus = true;
        ViewportSettings |= ViewportSettingsFlags.HasVerticalScrollBar;
    }

    /// <summary>换一组消息，重新排版并滚到底部。</summary>
    /// <param name="messages">消息流。</param>
    public void Show(IReadOnlyList<ChatMessage> messages)
    {
        _messages = messages;
        _streamingMessage = null;
        _streamingText = string.Empty;
        _pendingText.Clear();
        StopTypewriter();
        _builtWidth = -1;
        _stickToBottom = true;
        SetNeedsDraw();
    }

    /// <summary>开始一条流式消息。</summary>
    public void BeginStream(ChatMessage message)
    {
        _streamingMessage = message;
        _streamingText = string.Empty;
        _pendingText.Clear();
        StopTypewriter();
        _builtWidth = -1;
        _stickToBottom = true;
        SetNeedsDraw();
    }

    /// <summary>追加一段流式文本，按帧逐字显示。</summary>
    public void AppendStream(string delta)
    {
        if (delta.Length == 0)
        {
            return;
        }

        _pendingText.Append(delta);
        StartTypewriter();
    }

    /// <summary>结束流式消息，把剩余文本一次显示。</summary>
    public void EndStream()
    {
        FlushPending();
        StopTypewriter();
    }

    private void StartTypewriter()
    {
        if (_application is null)
        {
            FlushPending();
            return;
        }

        _typewriterToken ??= _application.AddTimeout(
            TimeSpan.FromMilliseconds(16),
            TypewriterTick);
    }

    private bool TypewriterTick()
    {
        if (_pendingText.Length == 0)
        {
            _typewriterToken = null;
            return false;
        }

        int count = Math.Min(4, _pendingText.Length);
        _streamingText += _pendingText.ToString(0, count);
        _pendingText.Remove(0, count);
        _builtWidth = -1;
        SetNeedsDraw();

        if (_pendingText.Length > 0)
        {
            return true;
        }

        _typewriterToken = null;
        return false;
    }

    private void FlushPending()
    {
        if (_pendingText.Length == 0)
        {
            return;
        }

        _streamingText += _pendingText.ToString();
        _pendingText.Clear();
        _builtWidth = -1;
        SetNeedsDraw();
    }

    private void StopTypewriter()
    {
        if (_typewriterToken is { } token && _application is not null)
        {
            _application.RemoveTimeout(token);
        }

        _typewriterToken = null;
    }

    /// <inheritdoc/>
    protected override bool OnKeyDown(Key key)
    {
        if (key == Key.CursorUp)
        {
            ScrollTo(Viewport.Y - 1);
        }
        else if (key == Key.CursorDown)
        {
            ScrollTo(Viewport.Y + 1);
        }
        else if (key == Key.PageUp)
        {
            ScrollTo(Viewport.Y - PageRows());
        }
        else if (key == Key.PageDown)
        {
            ScrollTo(Viewport.Y + PageRows());
        }
        else if (key == Key.Home)
        {
            ScrollTo(0);
        }
        else if (key == Key.End)
        {
            ScrollTo(_rows.Count);
        }
        else
        {
            return base.OnKeyDown(key);
        }

        key.Handled = true;

        return true;
    }

    /// <inheritdoc/>
    protected override bool OnMouseEvent(Mouse mouse)
    {
        if ((mouse.Flags & MouseFlags.WheeledUp) != 0)
        {
            ScrollTo(Viewport.Y - PageRows());
            mouse.Handled = true;

            return true;
        }

        if ((mouse.Flags & MouseFlags.WheeledDown) != 0)
        {
            ScrollTo(Viewport.Y + PageRows());
            mouse.Handled = true;

            return true;
        }

        return base.OnMouseEvent(mouse);
    }

    /// <inheritdoc/>
    protected override bool OnDrawingContent(DrawContext? context)
    {
        base.OnDrawingContent(context);
        BuildRows();

        int height = Math.Max(0, Viewport.Height);
        if (height == 0)
        {
            return true;
        }

        int max = Math.Max(0, _rows.Count - height);
        if (_stickToBottom || Viewport.Y > max)
        {
            _stickToBottom = false;
            Viewport = Viewport with { Y = max };
        }

        for (int row = 0; row < height && Viewport.Y + row < _rows.Count; row++)
        {
            TranscriptRow line = _rows[Viewport.Y + row];
            SetAttribute(ToneAdapter.ToAttribute(line.Tone));
            AddStr(0, row, Pad(line.Text));
        }

        SetAttribute(TuiAttribute.Default);

        return true;
    }

    private int PageRows() => Math.Max(1, Viewport.Height - 1);

    private void BuildRows()
    {
        int width = Math.Max(1, Viewport.Width);
        if (width == _builtWidth)
        {
            return;
        }

        _builtWidth = width;
        List<TranscriptRow> rows = [];

        foreach (ChatMessage message in _messages)
        {
            if (rows.Count > 0)
            {
                rows.Add(new TranscriptRow(string.Empty, Tone.Normal));
            }

            foreach (PageLine line in message.Lines)
            {
                foreach (string wrapped in TextFormatter.Format(
                    line.Text,
                    width,
                    Alignment.Start,
                    wordWrap: true,
                    multiLine: true))
                {
                    string text = message.FromUser ? PadToWidth(wrapped, width) : wrapped;
                    rows.Add(new TranscriptRow(text, line.Tone));
                }
            }
        }

        if (_streamingMessage is { } streaming)
        {
            if (rows.Count > 0)
            {
                rows.Add(new TranscriptRow(string.Empty, Tone.Normal));
            }

            foreach (PageLine line in streaming.Lines)
            {
                foreach (string wrapped in TextFormatter.Format(
                    line.Text,
                    width,
                    Alignment.Start,
                    wordWrap: true,
                    multiLine: true))
                {
                    rows.Add(new TranscriptRow(wrapped, line.Tone));
                }
            }

            if (_streamingText.Length > 0)
            {
                foreach (string wrapped in TextFormatter.Format(
                    _streamingText,
                    width,
                    Alignment.Start,
                    wordWrap: true,
                    multiLine: true))
                {
                    rows.Add(new TranscriptRow(wrapped, Tone.Normal));
                }
            }
        }

        _rows = rows;
        if (_contentHeight != rows.Count)
        {
            _contentHeight = rows.Count;
            SetContentHeight(rows.Count);
        }
    }

    private static string PadToWidth(string text, int width)
    {
        int columns = text.GetColumns();

        return columns >= width ? text : new string(' ', width - columns) + text;
    }

    private void ScrollTo(int offset)
    {
        int max = Math.Max(0, _rows.Count - Math.Max(0, Viewport.Height));
        int next = Math.Clamp(offset, 0, max);
        if (next == Viewport.Y)
        {
            return;
        }

        Viewport = Viewport with { Y = next };
        _stickToBottom = next >= max;
        SetNeedsDraw();
    }

    private string Pad(string text)
    {
        int width = Math.Max(0, Viewport.Width);
        int columns = text.GetColumns();

        return columns >= width ? text : text + new string(' ', width - columns);
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            StopTypewriter();
        }

        base.Dispose(disposing);
    }

    private readonly record struct TranscriptRow(string Text, Tone Tone);
}