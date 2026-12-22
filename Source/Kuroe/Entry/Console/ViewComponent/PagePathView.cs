using Terminal.Gui.Text;
using Terminal.Gui.ViewBase;
using Kuroe.Presentation.Contract;
using TuiAttribute = Terminal.Gui.Drawing.Attribute;

namespace Kuroe.Console.ViewComponent;

/// <summary>页面模板的页头：一行页面路径，按页面标题色调绘制，按可用宽度裁剪。</summary>
internal sealed class PagePathView : View
{
    private string _path = string.Empty;

    public PagePathView()
    {
        CanFocus = false;
        TabStop = TabBehavior.NoStop;
        Height = 1;
    }

    /// <summary>换一条页面路径并重绘。</summary>
    /// <param name="path">页面路径。</param>
    public void Show(string path)
    {
        _path = path;
        SetNeedsDraw();
    }

    /// <inheritdoc/>
    protected override bool OnDrawingContent(DrawContext? context)
    {
        base.OnDrawingContent(context);

        SetAttribute(ToneAdapter.ToAttribute(Tone.Page));
        AddStr(0, 0, Pad(_path));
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
