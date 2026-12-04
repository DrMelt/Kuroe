using System.Text.Json;
using Terminal.Gui.Configuration;

namespace Kuroe.Console.Views;

/// <summary>界面主题的应用：按主题名覆盖界面库静态方案，主题不支持时保留库默认值。
/// 主题只影响界面库自带视图与配色，不改变页面内容与命令。</summary>
internal static class TuiTheme
{
    /// <summary>应用一次主题。</summary>
    /// <param name="theme">主题名。</param>
    public static void Apply(string theme)
    {
        if (string.IsNullOrWhiteSpace(theme))
        {
            return;
        }

        try
        {
            TuiConfigurationBuilder builder = new("Kuroe")
            {
                RuntimeConfig = JsonSerializer.Serialize(new { Theme = theme }),
            };
            builder.ApplyToStaticFacades();
            builder.ThemeManager.SwitchTheme(theme);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            // 主题名不支持或配置不可用时沿用界面库默认方案。
        }
    }
}