using Terminal.Gui.Input;
using Xunit;

namespace Kuroe.Console.Tests;

/// <summary>全屏终端偏好的解析：通知行数按范围取值，按键无法解析时回退，默认主题与按键保持稳定。</summary>
public sealed class TuiPreferencesTests
{
    [Fact(DisplayName = "通知行数只接受零到二十的整数")]
    public void Notice_rows_are_bounded()
    {
        Assert.Equal(3, TuiPreferences.NoticeRowsOf("3"));
        Assert.Equal(0, TuiPreferences.NoticeRowsOf("0"));
        Assert.Null(TuiPreferences.NoticeRowsOf("-1"));
        Assert.Null(TuiPreferences.NoticeRowsOf("21"));
        Assert.Null(TuiPreferences.NoticeRowsOf("很多"));
        Assert.Null(TuiPreferences.NoticeRowsOf(null));
    }

    [Fact(DisplayName = "按键无法解析时使用回退值")]
    public void Invalid_keys_fall_back()
    {
        Assert.Equal(Key.F5, TuiPreferences.KeyOf("F5", Key.F1));
        Assert.Equal(Key.F1, TuiPreferences.KeyOf("不是按键", Key.F1));
        Assert.Equal(Key.F1, TuiPreferences.KeyOf(null, Key.F1));
    }

    [Fact(DisplayName = "默认主题与全局按键保持稳定")]
    public void Defaults_are_stable()
    {
        TuiPreferences preferences = new();

        Assert.Equal(TuiPreferences.DefaultTheme, preferences.Theme);
        Assert.Equal(Kuroe.Console.Presentation.NoticeRows.Capacity, preferences.NoticeRowCount);
        Assert.Equal(Key.Q.WithCtrl, preferences.QuitKey);
        Assert.Equal(Key.F5, preferences.RefreshKey);
        Assert.Equal(Key.F8, preferences.NoticesKey);
        Assert.Equal(Key.F1, preferences.HelpKey);
        Assert.Equal(Key.F9, preferences.OperationsKey);
    }

    [Fact(DisplayName = "操作列的按键按偏好解析，无法解析时回退 F9")]
    public void The_operations_key_falls_back_to_f9()
    {
        Assert.Equal(Key.F9, TuiPreferences.KeyOf(null, Key.F9));
        Assert.Equal(Key.F9, TuiPreferences.KeyOf("不是按键", Key.F9));
        Assert.Equal(Key.F7, TuiPreferences.KeyOf("F7", Key.F9));
    }
}