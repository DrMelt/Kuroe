using Terminal.Gui.Drawing;
using Kuroe.ConsoleTui.Presentation;
using TuiAttribute = Terminal.Gui.Drawing.Attribute;

namespace Kuroe.ConsoleTui.Views;

/// <summary>色调适配器：把语义色调转成界面库的颜色与属性，界面库类型只在这里出现。</summary>
internal static class ToneAdapter
{
    /// <summary>终端默认前景与背景的属性。</summary>
    public static TuiAttribute Plain => new(Color.White, Color.Black);

    /// <summary>色调对应的属性，只改前景色。</summary>
    public static TuiAttribute ToAttribute(Tone tone) => new(Foreground(tone), Color.Black, StyleOf(tone));

    /// <summary>色调对应的前景色。</summary>
    public static Color Foreground(Tone tone) => ToneTable.ColorOf(tone) switch
    {
        ToneColor.Green => Color.BrightGreen,
        ToneColor.Blue => Color.BrightBlue,
        ToneColor.Yellow => Color.BrightYellow,
        ToneColor.Red => Color.BrightRed,
        ToneColor.Grey => Color.DarkGray,
        ToneColor.Aqua => Color.BrightCyan,
        ToneColor.White => Color.White,
        ToneColor.Magenta => Color.BrightMagenta,
        ToneColor.Cyan => Color.Cyan,
        _ => Color.Gray,
    };

    /// <summary>页面标题与区块标题加粗，其余不加。</summary>
    private static TextStyle StyleOf(Tone tone) =>
        tone is Tone.Page or Tone.Section ? TextStyle.Bold : TextStyle.None;
}