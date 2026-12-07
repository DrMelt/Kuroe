using Terminal.Gui.Text;
using Terminal.Gui.ViewBase;
using Kuroe.Console.Presentation;
using TuiAttribute = Terminal.Gui.Drawing.Attribute;

namespace Kuroe.Console.Views;

/// <summary>页面模板的页脚：一行操作提示，键名与说明分别取色调；没有提示时不显示也不占行。</summary>
internal sealed class PageHintBarView : View
{
    private const string Separator = "  ";

    private IReadOnlyList<PageHint> _hints = [];

    public PageHintBarView()
    {
        CanFocus = false;
        TabStop = TabBehavior.NoStop;
    }

    /// <summary>是否存在可显示的提示。</summary>
    public bool HasHints => _hints.Count > 0;

    /// <summary>换一组提示并重绘。</summary>
    /// <param name="hints">操作提示。</param>
    public void Show(IReadOnlyList<PageHint> hints)
    {
        _hints = hints;
        SetNeedsDraw();
    }

    /// <inheritdoc/>
    protected override bool OnDrawingContent(DrawContext? context)
    {
        base.OnDrawingContent(context);

        int width = Math.Max(0, Viewport.Width);
        int x = 0;
        for (int index = 0; index < _hints.Count && x < width; index++)
        {
            if (index > 0)
            {
                x = Add(x, Separator, Tone.Hint);
            }

            PageHint hint = _hints[index];
            x = Add(x, hint.Key, Tone.Key);
            if (x >= width)
            {
                break;
            }

            x = Add(x, " ", Tone.Hint);
            x = Add(x, hint.Text, Tone.Hint);
        }

        if (x < width)
        {
            SetAttribute(TuiAttribute.Default);
            AddStr(x, 0, new string(' ', width - x));
        }

        SetAttribute(TuiAttribute.Default);

        return true;
    }

    private int Add(int x, string text, Tone tone)
    {
        if (x >= Viewport.Width)
        {
            return x;
        }

        SetAttribute(ToneAdapter.ToAttribute(tone));
        AddStr(x, 0, text);

        return x + text.GetColumns();
    }
}