using Terminal.Gui.Input;
using Terminal.Gui.Text;
using Terminal.Gui.ViewBase;
using Kuroe.Console.Ports;
using Kuroe.Console.Presentation;
using TuiAttribute = Terminal.Gui.Drawing.Attribute;

namespace Kuroe.Console.Views;

/// <summary>消息流：用户消息右对齐，助手消息左对齐，按宽度换行，新内容自动滚到底部。</summary>
internal sealed class ChatTranscriptView : View
{
    private IReadOnlyList<ChatMessage> _messages = [];
    private IReadOnlyList<TranscriptRow> _rows = [];
    private int _builtWidth = -1;
    private int _contentHeight = -1;
    private bool _stickToBottom;

    public ChatTranscriptView()
    {
        CanFocus = true;
        ViewportSettings |= ViewportSettingsFlags.HasVerticalScrollBar;
    }

    /// <summary>换一组消息，重新排版并滚到底部。</summary>
    /// <param name="messages">消息流。</param>
    public void Show(IReadOnlyList<ChatMessage> messages)
    {
        _messages = messages;
        _builtWidth = -1;
        _stickToBottom = true;
        SetNeedsDraw();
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

            if (message.Speaker.Length > 0)
            {
                string speaker = message.FromUser
                    ? PadToWidth(message.Speaker, width)
                    : message.Speaker;
                rows.Add(new TranscriptRow(speaker, message.SpeakerTone));
            }

            foreach (string line in TextFormatter.Format(
                message.Text,
                width,
                Alignment.Start,
                wordWrap: true,
                multiLine: true))
            {
                string text = message.FromUser ? PadToWidth(line, width) : line;
                rows.Add(new TranscriptRow(text, message.TextTone));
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
        SetNeedsDraw();
    }

    private string Pad(string text)
    {
        int width = Math.Max(0, Viewport.Width);
        int columns = text.GetColumns();

        return columns >= width ? text : text + new string(' ', width - columns);
    }

    private readonly record struct TranscriptRow(string Text, Tone Tone);
}