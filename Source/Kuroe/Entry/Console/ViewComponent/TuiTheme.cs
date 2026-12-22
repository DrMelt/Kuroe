using Terminal.Gui.Configuration;
using Terminal.Gui.Drawing;
using TuiAttribute = Terminal.Gui.Drawing.Attribute;

namespace Kuroe.Console.ViewComponent;

/// <summary>界面主题的应用：按主题名覆盖界面库静态方案，主题不支持时保留库默认值。
/// 主题只影响界面库自带视图与配色，不改变页面内容与命令。可编辑控件在主题未给出输入底色时补上区别于页面背景的底色。</summary>
internal static class TuiTheme
{
    /// <summary>主题未给出输入底色时，可编辑控件的背景色。</summary>
    private static readonly Color InputBackground = new(StandardColor.Charcoal);

    /// <summary>应用一次主题，并为可编辑控件补上输入底色。</summary>
    /// <param name="theme">主题名。</param>
    public static void Apply(string theme)
    {
        if (!string.IsNullOrWhiteSpace(theme))
        {
            try
            {
                TuiConfigurationBuilder builder = new("Kuroe");
                builder.ApplyToStaticFacades();
                builder.ThemeManager.SwitchTheme(theme);
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
            {
                // 主题名不支持或配置不可用时沿用界面库默认方案。
            }
        }

        ApplyInputBackground();
    }

    /// <summary>把 Base 方案的 Editable 背景补为输入底色，主题已有输入底色时保持不变。</summary>
    internal static void ApplyInputBackground()
    {
        if (SchemeManager.SchemesToSchemeName(Schemes.Base) is not { } name
            || !SchemeManager.TryGetScheme(name, out Scheme? scheme)
            || WithInputBackground(scheme) is not { } updated)
        {
            return;
        }

        SchemeManager.AddScheme(name, updated);
    }

    /// <summary>可编辑背景透明时返回补上输入底色的方案，已有输入底色时返回空。</summary>
    /// <param name="scheme">当前 Base 方案。</param>
    internal static Scheme? WithInputBackground(Scheme scheme)
    {
        TuiAttribute editable = scheme.GetAttributeForRole(VisualRole.Editable);
        if (editable.Background != Color.None)
        {
            return null;
        }

        return new Scheme(scheme)
        {
            Editable = new TuiAttribute(editable.Foreground, InputBackground, editable.Style),
        };
    }

    /// <summary>表头方案：聚焦时沿用 Normal 的背景，保留聚焦的前景色与样式，列标题不出现块状底色。</summary>
    /// <param name="scheme">表格当前方案。</param>
    internal static Scheme HeaderScheme(Scheme scheme)
    {
        TuiAttribute normal = scheme.GetAttributeForRole(VisualRole.Normal);
        TuiAttribute focus = scheme.GetAttributeForRole(VisualRole.Focus);

        return new Scheme(scheme)
        {
            Focus = new TuiAttribute(focus.Foreground, normal.Background, focus.Style),
        };
    }
}
