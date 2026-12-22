using Terminal.Gui.Drawing;
using Kuroe.Presentation.Contract;
using Kuroe.Presentation;
using TuiAttribute = Terminal.Gui.Drawing.Attribute;

namespace Kuroe.Console.ViewComponent;

/// <summary>色调适配器：把语义色调转成界面库的颜色与属性，界面库类型只在这里出现。</summary>
internal static class ToneAdapter
{
    /// <summary>色调对应的属性，只改前景色，背景沿用终端与主题的默认背景。</summary>
    public static TuiAttribute ToAttribute(Tone tone) => new(Foreground(tone), Color.None, StyleOf(tone));

    /// <summary>表格整行使用的方案：正常角色取色调前景，背景沿用表格方案，聚焦与选中角色保留原样。</summary>
    /// <param name="tone">行色调。</param>
    /// <param name="basis">表格当前方案。</param>
    public static Scheme TableScheme(Tone tone, Scheme basis)
    {
        TuiAttribute normal = basis.GetAttributeForRole(VisualRole.Normal);
        TuiAttribute colored = ToAttribute(tone);

        return new Scheme(basis)
        {
            Normal = new TuiAttribute(colored.Foreground, normal.Background, colored.Style),
        };
    }

    /// <summary>只读表格行使用的方案：正常角色取色调前景，聚焦与选中角色与正常角色相同，选中不改变外观。</summary>
    /// <param name="tone">行色调。</param>
    /// <param name="basis">表格当前方案。</param>
    public static Scheme ReadOnlyTableScheme(Tone tone, Scheme basis)
    {
        TuiAttribute normal = basis.GetAttributeForRole(VisualRole.Normal);
        TuiAttribute visible = new(ToAttribute(tone).Foreground, normal.Background, StyleOf(tone));

        return new Scheme(basis)
        {
            Normal = visible,
            Focus = visible,
            Active = visible,
        };
    }

    /// <summary>树节点使用的方案：正常角色取色调前景，聚焦与选中角色保留原样。</summary>
    /// <param name="tone">节点色调。</param>
    /// <param name="basis">树当前方案。</param>
    public static Scheme TreeScheme(Tone tone, Scheme basis) => TableScheme(tone, basis);

    /// <summary>只读树节点使用的方案：聚焦与选中角色与正常角色相同，选中不改变外观。</summary>
    /// <param name="basis">树当前方案。</param>
    public static Scheme ReadOnlyTreeScheme(Scheme basis)
    {
        TuiAttribute normal = basis.GetAttributeForRole(VisualRole.Normal);

        return new Scheme(basis)
        {
            Focus = normal,
            Active = normal,
        };
    }

    /// <summary>带色调的只读树节点方案：聚焦、选中与正常角色都取色调前景，选中不改变外观。</summary>
    /// <param name="tone">节点色调。</param>
    /// <param name="basis">树当前方案。</param>
    public static Scheme ReadOnlyTreeScheme(Tone tone, Scheme basis)
    {
        Scheme readOnly = ReadOnlyTreeScheme(basis);
        TuiAttribute normal = basis.GetAttributeForRole(VisualRole.Normal);
        TuiAttribute visible = new(ToAttribute(tone).Foreground, normal.Background, StyleOf(tone));

        return new Scheme(readOnly)
        {
            Normal = visible,
            Focus = visible,
            Active = visible,
        };
    }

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
