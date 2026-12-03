using Terminal.Gui.ViewBase;
using Kuroe.ConsoleTui.Presentation;
using TuiAttribute = Terminal.Gui.Drawing.Attribute;

namespace Kuroe.ConsoleTui.Views;

/// <summary>按语义色调画出一行说明文字的显示区：输入项标签与用法提示各取各自色调，
/// 颜色仍由 <see cref="ToneAdapter"/> 决定。</summary>
/// <param name="text">要显示的一行文字。</param>
/// <param name="tone">呈现色调。</param>
internal sealed class ToneLabelView(string text, Tone tone) : View
{
    /// <inheritdoc/>
    protected override bool OnDrawingContent(DrawContext? context)
    {
        base.OnDrawingContent(context);

        SetAttribute(ToneAdapter.ToAttribute(tone));
        AddStr(0, 0, text);
        SetAttribute(TuiAttribute.Default);

        return true;
    }
}