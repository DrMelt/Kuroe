using Terminal.Gui.ViewBase;
using Kuroe.Console.Ports;
using Kuroe.Console.Presentation;
using TuiAttribute = Terminal.Gui.Drawing.Attribute;

namespace Kuroe.Console.Views;

/// <summary>页面正文的显示区：首行按页面标题的色调画出层级路径，其余逐行按色调画出内容行，
/// 超出可见高度时截断。</summary>
internal sealed class PageBodyView : View
{
    private string _title = string.Empty;
    private IReadOnlyList<ContentLine> _lines = [];
    private int _offset;

    /// <summary>换一组标题与内容行并重绘，滚动位置回到顶部。</summary>
    /// <param name="title">页面标题文案。</param>
    /// <param name="lines">正文行。</param>
    public void Show(string title, IReadOnlyList<ContentLine> lines)
    {
        _title = title;
        _lines = lines;
        _offset = 0;
        SetNeedsDraw();
    }

    /// <summary>按行滚动正文，滚动范围不越过内容首尾。</summary>
    /// <param name="lines">向下为正的行数。</param>
    public void ScrollBy(int lines)
    {
        int rows = Math.Max(0, Viewport.Height - PageLabels.TitleRows);
        int max = Math.Max(0, _lines.Count - rows);
        int next = Math.Clamp(_offset + lines, 0, max);
        if (next == _offset)
        {
            return;
        }

        _offset = next;
        SetNeedsDraw();
    }

    /// <inheritdoc/>
    protected override bool OnDrawingContent(DrawContext? context)
    {
        base.OnDrawingContent(context);

        SetAttribute(ToneAdapter.ToAttribute(Tone.Page));
        AddStr(0, 0, _title);

        int rows = Math.Max(0, Viewport.Height - PageLabels.TitleRows);
        for (int row = 0; row < rows && _offset + row < _lines.Count; row++)
        {
            ContentLine line = _lines[_offset + row];
            SetAttribute(ToneAdapter.ToAttribute(line.Tone));
            AddStr(0, PageLabels.TitleRows + row, line.Text);
        }

        SetAttribute(TuiAttribute.Default);

        return true;
    }
}

/// <summary>通知与诊断的显示区：首行是区块标题，其后保留最近若干行，每来一行重绘。
/// 可见行数与保留行数对齐，刚冲刷的一行始终可见；可见行数不足时与末行对齐，先舍去最早的。</summary>
internal sealed class NoticeLogView : View
{
    /// <summary>保留的行数，超出时丢弃最早的。</summary>
    public const int Capacity = NoticeRows.Capacity;

    private readonly Queue<ContentLine> _lines = new();

    /// <summary>追加一行并重绘。</summary>
    public void Append(string text, Tone tone)
    {
        _lines.Enqueue(new ContentLine(text, tone));
        while (_lines.Count > Capacity)
        {
            _lines.Dequeue();
        }

        SetNeedsDraw();
    }

    /// <inheritdoc/>
    protected override bool OnDrawingContent(DrawContext? context)
    {
        base.OnDrawingContent(context);

        SetAttribute(ToneAdapter.ToAttribute(Tone.Section));
        AddStr(0, 0, PageLabels.NoticeSection);

        ContentLine[] lines = [.. _lines];
        int rows = Math.Max(0, Viewport.Height - PageLabels.SectionRows);
        int shown = Math.Min(rows, lines.Length);
        int first = NoticeRows.FirstVisible(lines.Length, rows);
        for (int index = 0; index < shown; index++)
        {
            ContentLine line = lines[first + index];
            SetAttribute(ToneAdapter.ToAttribute(line.Tone));
            AddStr(0, PageLabels.SectionRows + index, line.Text);
        }

        SetAttribute(TuiAttribute.Default);

        return true;
    }
}