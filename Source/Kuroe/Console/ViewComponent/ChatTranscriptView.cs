using Terminal.Gui.App;
using Terminal.Gui.Drawing;
using Terminal.Gui.Input;
using Terminal.Gui.Text;
using Terminal.Gui.ViewBase;
using Kuroe.Console.PortContract;
using Kuroe.Console.Presentation;
using Kuroe.Console.ViewModel;
using Kuroe.Kernel.Presentation.Contract;
using TuiAttribute = Terminal.Gui.Drawing.Attribute;

namespace Kuroe.Console.ViewComponent;

/// <summary>消息流：用户消息右对齐，助手消息左对齐，按宽度换行，内容顺序和可折叠段由消息流 ViewModel 给出。
/// 视图只按行模型绘制、把按键与鼠标翻译成 ViewModel 动作，并维护按宽度缓存的行布局与视口位置；
/// 视图绘制不修改 ViewModel 状态。</summary>
internal sealed class ChatTranscriptView : View
{
    private const string CollapsedGlyph = "▸";
    private const string ExpandedGlyph = "▾";
    private const int BodyIndent = 2;
    private const int WheelRows = 3;
    private const int RevealPerFrame = 4;
    private static readonly TimeSpan RevealInterval = TimeSpan.FromMilliseconds(16);

    private readonly IApplication? _application;
    private TranscriptViewModel _transcript;
    private List<TranscriptRow> _rows = [];
    private int _builtWidth = -1;
    private bool _dirty = true;
    private bool _adjustingViewport;
    private int _observedViewportY;
    private object? _typewriterToken;

    public ChatTranscriptView(IApplication? application = null, TranscriptViewModel? transcript = null)
    {
        _application = application;
        _transcript = transcript ?? new TranscriptViewModel();
        _transcript.Changed += OnTranscriptChanged;
        _transcript.ReplyPending += OnReplyPending;
        CanFocus = true;
        ViewportSettings |= ViewportSettingsFlags.HasVerticalScrollBar;
    }

    /// <summary>当前正文行数，可折叠段展开时按换行后的行数计入。</summary>
    public int ContentRows
    {
        get
        {
            BuildRows();

            return _rows.Count;
        }
    }

    /// <summary>当前选中块头部的稳定标识，没有块时为空。</summary>
    public string? SelectedKey => _transcript.SelectedKey;

    /// <summary>某一可折叠块当前是否展开。</summary>
    /// <param name="key">块的稳定标识。</param>
    public bool IsExpanded(string key) => _transcript.IsExpanded(key);

    /// <summary>当前会话标识。</summary>
    public string? ConversationKey => _transcript.ConversationKey;

    /// <summary>换绑消息流 ViewModel，用于长期持有的会话 ViewModel 首次接到视图时。</summary>
    /// <param name="transcript">消息流 ViewModel。</param>
    public void Bind(TranscriptViewModel transcript)
    {
        if (ReferenceEquals(_transcript, transcript))
        {
            return;
        }

        _transcript.Changed -= OnTranscriptChanged;
        _transcript.ReplyPending -= OnReplyPending;
        StopTypewriter();
        _transcript = transcript;
        _transcript.Changed += OnTranscriptChanged;
        _transcript.ReplyPending += OnReplyPending;
        _builtWidth = -1;
        _dirty = true;
        ObserveViewport();
        AdjustViewport();
        SetNeedsDraw();
    }

    /// <summary>某一正文行的文本，供用例按行断言。</summary>
    /// <param name="row">正文行号。</param>
    internal string TextAt(int row)
    {
        BuildRows();

        return row >= 0 && row < _rows.Count ? _rows[row].Text : string.Empty;
    }

    /// <summary>结束当前流式消息，把剩余文本一次显示。</summary>
    public void EndStream()
    {
        StopTypewriter();
        _transcript.EndStream();
    }

    /// <inheritdoc/>
    protected override bool OnKeyDown(Key key)
    {
        bool handled;
        if (key == Key.CursorUp)
        {
            handled = _transcript.HasBlocks ? MoveSelection(-1) : ScrollByKey(-1);
        }
        else if (key == Key.CursorDown)
        {
            handled = _transcript.HasBlocks ? MoveSelection(1) : ScrollByKey(1);
        }
        else if (key == Key.Enter || key == Key.Space)
        {
            handled = ToggleSelected();
        }
        else if (key == Key.CursorLeft)
        {
            handled = CollapseSelected();
        }
        else if (key == Key.CursorRight)
        {
            handled = ExpandSelected();
        }
        else if (key == Key.PageUp)
        {
            ScrollTo(Viewport.Y - PageRows());
            handled = true;
        }
        else if (key == Key.PageDown)
        {
            ScrollTo(Viewport.Y + PageRows());
            handled = true;
        }
        else if (key == Key.Home)
        {
            ScrollTo(0);
            handled = true;
        }
        else if (key == Key.End)
        {
            BuildRows();
            ScrollTo(_rows.Count);
            handled = true;
        }
        else
        {
            return base.OnKeyDown(key);
        }

        if (!handled)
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
            ScrollTo(Viewport.Y - WheelRows);
            mouse.Handled = true;

            return true;
        }

        if ((mouse.Flags & MouseFlags.WheeledDown) != 0)
        {
            ScrollTo(Viewport.Y + WheelRows);
            mouse.Handled = true;

            return true;
        }

        BuildRows();
        if ((mouse.IsSingleClicked || mouse.IsDoubleClicked)
            && mouse.Position is { } position
            && HitRow(position.Y) is { } row)
        {
            TranscriptRow line = _rows[row];
            if (line.IsHeader && line.Key is { } blockKey)
            {
                SetFocus();
                _transcript.Select(blockKey);
                if (mouse.IsDoubleClicked)
                {
                    _transcript.Toggle(blockKey);
                }

                EnsureSelectedVisible();
                mouse.Handled = true;

                return true;
            }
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

        ClampViewport();
        if (_transcript.FollowsTail && Viewport.Y != MaxOffset())
        {
            SetViewportY(MaxOffset());
        }

        string? selected = _transcript.SelectedKey;
        for (int row = 0; row < height && Viewport.Y + row < _rows.Count; row++)
        {
            TranscriptRow line = _rows[Viewport.Y + row];
            if (line.IsHeader && string.Equals(line.Key, selected, StringComparison.Ordinal))
            {
                SetAttributeForRole(HasFocus ? VisualRole.Focus : VisualRole.Active);
            }
            else
            {
                SetAttribute(ToneAdapter.ToAttribute(line.Tone));
            }

            AddStr(0, row, Pad(line.Text));
        }

        SetAttribute(TuiAttribute.Default);

        return true;
    }

    /// <inheritdoc/>
    protected override void OnViewportChanged(DrawEventArgs e)
    {
        base.OnViewportChanged(e);
        if (Viewport.Width != _builtWidth)
        {
            _dirty = true;
        }

        if (!_adjustingViewport)
        {
            if (HasViewport() && Viewport.Y != _observedViewportY)
            {
                _transcript.SetFollowsTail(Viewport.Y >= MaxOffset());
            }

            ObserveViewport();
        }

        SetNeedsDraw();
    }

    /// <inheritdoc/>
    protected override void OnHasFocusChanged(bool newHasFocus, View? previousFocusedView, View? focusedView) =>
        SetNeedsDraw();

    private void OnTranscriptChanged()
    {
        _builtWidth = -1;
        _dirty = true;
        if (!_transcript.FollowsTail)
        {
            ClampViewport();
            SetNeedsDraw();

            return;
        }

        AdjustViewport();
        SetNeedsDraw();
    }

    private void OnReplyPending()
    {
        if (_application is null)
        {
            _transcript.FlushPending();
            return;
        }

        StartTypewriter();
    }

    private void StartTypewriter()
    {
        _typewriterToken ??= _application?.AddTimeout(RevealInterval, TypewriterTick);
    }

    private bool TypewriterTick()
    {
        if (!_transcript.RevealNext(RevealPerFrame))
        {
            _typewriterToken = null;

            return false;
        }

        return true;
    }

    private void StopTypewriter()
    {
        if (_typewriterToken is { } token && _application is not null)
        {
            _application.RemoveTimeout(token);
        }

        _typewriterToken = null;
    }

    private int PageRows() => Math.Max(1, Viewport.Height - 1);

    private bool MoveSelection(int delta)
    {
        if (!_transcript.MoveSelection(delta))
        {
            return false;
        }

        EnsureSelectedVisible();

        return true;
    }

    private bool ToggleSelected()
    {
        string? key = _transcript.SelectedKey;
        if (!_transcript.ToggleSelected())
        {
            return false;
        }

        EnsureSelectedVisible(includeBody: key is not null && _transcript.IsExpanded(key));

        return true;
    }

    private bool CollapseSelected()
    {
        if (!_transcript.CollapseSelected())
        {
            return false;
        }

        EnsureSelectedVisible();

        return true;
    }

    private bool ExpandSelected()
    {
        if (!_transcript.ExpandSelected())
        {
            return false;
        }

        EnsureSelectedVisible(includeBody: true);

        return true;
    }

    private bool ScrollByKey(int delta)
    {
        ScrollTo(Viewport.Y + delta);

        return true;
    }

    private void EnsureSelectedVisible(bool includeBody = false)
    {
        BuildRows();
        if (_transcript.SelectedKey is not { } key || HeaderRow(key) is not { } row)
        {
            return;
        }

        EnsureRowVisible(row);
        if (includeBody && row + 1 < _rows.Count)
        {
            EnsureRowVisible(row + 1);
        }
    }

    private void EnsureRowVisible(int row)
    {
        int height = Math.Max(1, Viewport.Height);
        if (row < Viewport.Y)
        {
            ScrollTo(row);
        }
        else if (row >= Viewport.Y + height)
        {
            ScrollTo(row - height + 1);
        }
    }

    private int? HeaderRow(string key)
    {
        for (int row = 0; row < _rows.Count; row++)
        {
            if (_rows[row].IsHeader && string.Equals(_rows[row].Key, key, StringComparison.Ordinal))
            {
                return row;
            }
        }

        return null;
    }

    private void BuildRows()
    {
        int width = Math.Max(1, Viewport.Width);
        if (!_dirty && width == _builtWidth)
        {
            return;
        }

        _dirty = false;
        _builtWidth = width;
        List<TranscriptRow> rows = [];
        foreach (ChatMessage message in _transcript.Messages)
        {
            AppendMessage(rows, message, width);
        }

        _rows = rows;
        bool previous = _adjustingViewport;
        _adjustingViewport = true;
        try
        {
            SetContentHeight(rows.Count);
        }
        finally
        {
            _adjustingViewport = previous;
        }

        ObserveViewport();
    }

    private void AppendMessage(List<TranscriptRow> rows, ChatMessage message, int width)
    {
        if (rows.Count > 0)
        {
            rows.Add(new TranscriptRow(string.Empty, Tone.Normal));
        }

        foreach (ChatPart part in message.Parts)
        {
            switch (part)
            {
                case ChatPart.Text text:
                    foreach (PageLine line in text.Lines)
                    {
                        AppendLine(rows, line, message.FromUser, width);
                    }

                    break;

                case ChatPart.Block block:
                    AppendBlock(rows, block, width);

                    break;
            }
        }
    }

    private static void AppendLine(List<TranscriptRow> rows, PageLine line, bool fromUser, int width)
    {
        foreach (string wrapped in TextFormatter.Format(
            line.Text,
            width,
            Alignment.Start,
            wordWrap: true,
            multiLine: true))
        {
            string text = fromUser ? PadToWidth(wrapped, width) : wrapped;
            rows.Add(new TranscriptRow(text, line.Tone));
        }
    }

    private void AppendBlock(List<TranscriptRow> rows, ChatPart.Block block, int width)
    {
        bool expanded = _transcript.IsExpanded(block.Key);
        rows.Add(new TranscriptRow(
            $"{(expanded ? ExpandedGlyph : CollapsedGlyph)} {block.Header}",
            block.HeaderTone,
            true,
            block.Key));
        if (!expanded)
        {
            return;
        }

        if (block.Body.Length == 0)
        {
            rows.Add(new TranscriptRow(new string(' ', BodyIndent) + "—", block.BodyTone, false, block.Key));

            return;
        }

        foreach (string line in RecordText.Lines(block.Body))
        {
            foreach (string wrapped in TextFormatter.Format(
                line,
                Math.Max(1, width - BodyIndent),
                Alignment.Start,
                wordWrap: true,
                multiLine: true))
            {
                rows.Add(new TranscriptRow(
                    new string(' ', BodyIndent) + wrapped,
                    block.BodyTone,
                    false,
                    block.Key));
            }
        }
    }

    private static string PadToWidth(string text, int width)
    {
        int columns = text.GetColumns();

        return columns >= width ? text : new string(' ', width - columns) + text;
    }

    private void ScrollTo(int offset)
    {
        BuildRows();
        int max = MaxOffset();
        int next = Math.Clamp(offset, 0, max);
        _transcript.SetFollowsTail(next >= max);
        SetViewportY(next);
    }

    private int MaxOffset() => Math.Max(0, _rows.Count - Math.Max(0, Viewport.Height));

    private void AdjustViewport()
    {
        BuildRows();
        if (!HasViewport())
        {
            return;
        }

        if (MaxOffset() == 0)
        {
            _transcript.SetFollowsTail(true);
        }

        if (_transcript.FollowsTail)
        {
            SetViewportY(MaxOffset());

            return;
        }

        ClampViewport();
    }

    private bool HasViewport() => Viewport.Height > 0;

    private void ClampViewport()
    {
        int max = MaxOffset();
        if (Viewport.Y > max)
        {
            SetViewportY(max);
            _transcript.SetFollowsTail(true);
        }
    }

    private void SetViewportY(int target)
    {
        if (Viewport.Y == target)
        {
            ObserveViewport();

            return;
        }

        bool previous = _adjustingViewport;
        _adjustingViewport = true;
        try
        {
            Viewport = Viewport with { Y = target };
        }
        finally
        {
            _adjustingViewport = previous;
        }

        ObserveViewport();
        SetNeedsDraw();
    }

    private void ObserveViewport() => _observedViewportY = Viewport.Y;

    private int? HitRow(int viewportRow)
    {
        int row = Viewport.Y + viewportRow;

        return row >= 0 && row < _rows.Count ? row : null;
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
            _transcript.Changed -= OnTranscriptChanged;
            _transcript.ReplyPending -= OnReplyPending;
            StopTypewriter();
        }

        base.Dispose(disposing);
    }

    private readonly record struct TranscriptRow(string Text, Tone Tone, bool IsHeader = false, string? Key = null);
}
