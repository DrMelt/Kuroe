using Terminal.Gui.Input;

namespace Kuroe.Console;

/// <summary>全屏终端的外观与按键偏好：主题、通知保留行数与五个全局命令的按键。
/// 未给出或取值无效时使用默认值，环境变量只覆盖给出的项。</summary>
internal sealed record TuiPreferences
{
    /// <summary>默认主题名。</summary>
    public const string DefaultTheme = "Dark";

    /// <summary>主题名，交给界面库的主题管理器。</summary>
    public string Theme { get; init; } = DefaultTheme;

    /// <summary>通知区保留的行数，超出时丢弃最早的。</summary>
    public int NoticeRowCount { get; init; } = Presentation.Contract.NoticeRows.Capacity;

    /// <summary>退出键，Ctrl+Q 默认。</summary>
    public Key QuitKey { get; init; } = Key.Q.WithCtrl;

    /// <summary>刷新键，F5 默认。</summary>
    public Key RefreshKey { get; init; } = Key.F5;

    /// <summary>通知开关键，F8 默认。</summary>
    public Key NoticesKey { get; init; } = Key.F8;

    /// <summary>帮助键，F1 默认。</summary>
    public Key HelpKey { get; init; } = Key.F1;

    /// <summary>操作列展开与收起的按键，F9 默认。</summary>
    public Key OperationsKey { get; init; } = Key.F9;

    /// <summary>从环境变量读取偏好，未给出或无效的项保持默认。主题变量为 KUROE_TUI_THEME，
    /// 通知行数为 KUROE_TUI_NOTICE_ROWS，按键为 KUROE_TUI_KEY_QUIT、KUROE_TUI_KEY_REFRESH、
    /// KUROE_TUI_KEY_NOTICES、KUROE_TUI_KEY_HELP 与 KUROE_TUI_KEY_OPERATIONS。</summary>
    public static TuiPreferences FromEnvironment()
    {
        TuiPreferences defaults = new();

        return defaults with
        {
            Theme = StringOf("KUROE_TUI_THEME") ?? defaults.Theme,
            NoticeRowCount = NoticeRowsOf(Environment.GetEnvironmentVariable("KUROE_TUI_NOTICE_ROWS")) ?? defaults.NoticeRowCount,
            QuitKey = KeyOf("KUROE_TUI_KEY_QUIT", defaults.QuitKey),
            RefreshKey = KeyOf("KUROE_TUI_KEY_REFRESH", defaults.RefreshKey),
            NoticesKey = KeyOf("KUROE_TUI_KEY_NOTICES", defaults.NoticesKey),
            HelpKey = KeyOf("KUROE_TUI_KEY_HELP", defaults.HelpKey),
            OperationsKey = KeyOf("KUROE_TUI_KEY_OPERATIONS", defaults.OperationsKey),
        };
    }

    /// <summary>解析通知保留行数，非整数或越界时为空。</summary>
    /// <param name="text">文本。</param>
    public static int? NoticeRowsOf(string? text) =>
        int.TryParse(text, out int rows) && rows is >= 0 and <= 20 ? rows : null;

    /// <summary>解析按键，无法解析时使用回退值。</summary>
    /// <param name="text">文本，例如 Ctrl+Q 或 F5。</param>
    /// <param name="fallback">解析失败时的按键。</param>
    public static Key KeyOf(string? text, Key fallback) =>
        !string.IsNullOrWhiteSpace(text) && Key.TryParse(text.Trim(), out Key key) && key != Key.Empty
            ? key
            : fallback;

    private static string? StringOf(string name) =>
        Environment.GetEnvironmentVariable(name) is { Length: > 0 } value ? value : null;
}
