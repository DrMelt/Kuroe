using Terminal.Gui.Input;
using Terminal.Gui.Text;
using Terminal.Gui.ViewBase;
using Kuroe.Presentation.Contract;
using TuiAttribute = Terminal.Gui.Drawing.Attribute;

namespace Kuroe.Console.ViewComponent;

/// <summary>按色调逐行画出的固定文本区。行数由外部高度约束，鼠标滚轮交给所在区域。</summary>
internal sealed class ToneLinesView : View
{
    /// <summary>滚轮一次移动的行数。</summary>
    private const int WheelRows = 3;

    private IReadOnlyList<PageLine> _lines = [];

    /// <summary>请求所在区域滚动，行数向下为正。</summary>
    public event Action<int>? ScrollRequested;

    /// <summary>内容行数。</summary>
    public int ContentRows => _lines.Count;

    /// <summary>当前行内容签名，供调用方判断是否需要重设。</summary>
    public string Signature => string.Join('\n', _lines.Select(line => $"{line.Text}:{line.Tone}"));

    /// <summary>换一组行并重绘。</summary>
    /// <param name="lines">内容行。</param>
    public void Show(IReadOnlyList<PageLine> lines)
    {
        _lines = lines;
        SetNeedsDraw();
    }

    /// <inheritdoc/>
    protected override bool OnMouseEvent(Mouse mouse)
    {
        if ((mouse.Flags & MouseFlags.WheeledUp) != 0)
        {
            ScrollRequested?.Invoke(-WheelRows);
            mouse.Handled = true;

            return true;
        }

        if ((mouse.Flags & MouseFlags.WheeledDown) != 0)
        {
            ScrollRequested?.Invoke(WheelRows);
            mouse.Handled = true;

            return true;
        }

        return base.OnMouseEvent(mouse);
    }

    /// <inheritdoc/>
    protected override bool OnDrawingContent(DrawContext? context)
    {
        base.OnDrawingContent(context);

        int rows = Math.Max(0, Viewport.Height);
        for (int row = 0; row < rows && row < _lines.Count; row++)
        {
            PageLine line = _lines[row];
            SetAttribute(ToneAdapter.ToAttribute(line.Tone));
            AddStr(0, row, Pad(line.Text));
        }

        SetAttribute(TuiAttribute.Default);

        return true;
    }

    private string Pad(string text)
    {
        int width = Math.Max(0, Viewport.Width);
        int columns = text.GetColumns();

        return columns >= width ? text : text + new string(' ', width - columns);
    }
}
