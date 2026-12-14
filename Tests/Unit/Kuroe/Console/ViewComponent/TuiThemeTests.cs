using Kuroe.Console.ViewComponent;
using Terminal.Gui.Drawing;
using Xunit;
using TuiAttribute = Terminal.Gui.Drawing.Attribute;

namespace Kuroe.Console.Tests.ViewComponent;

/// <summary>输入底色：主题未给出可编辑背景时补上区别于页面背景的底色，已有输入底色时不覆盖。</summary>
public sealed class TuiThemeTests
{
    [Fact(DisplayName = "可编辑输入背景透明时补上输入底色")]
    public void ATransparentInputBackgroundGetsTheInputColor()
    {
        Scheme scheme = new()
        {
            Normal = new TuiAttribute(Color.Gray, Color.None),
            Editable = new TuiAttribute(Color.Gray, Color.None, TextStyle.Italic),
        };

        Scheme updated = Assert.IsType<Scheme>(TuiTheme.WithInputBackground(scheme));

        TuiAttribute editable = updated.GetAttributeForRole(VisualRole.Editable);
        Assert.Equal(new Color(StandardColor.Charcoal), editable.Background);
        Assert.Equal(Color.Gray, editable.Foreground);
        Assert.Equal(TextStyle.Italic, editable.Style);
    }

    [Fact(DisplayName = "主题已有输入背景时保持原样")]
    public void AnExistingInputBackgroundIsKept()
    {
        Scheme scheme = new()
        {
            Normal = new TuiAttribute(Color.Black, Color.White),
            Editable = new TuiAttribute(Color.Black, new Color(StandardColor.LemonChiffon)),
        };

        Assert.Null(TuiTheme.WithInputBackground(scheme));
    }

    [Fact(DisplayName = "表头聚焦时沿用页面背景")]
    public void TheHeaderKeepsThePageBackgroundWhenFocused()
    {
        Scheme scheme = new()
        {
            Normal = new TuiAttribute(Color.Gray, Color.None),
            Focus = new TuiAttribute(Color.White, new Color(StandardColor.Charcoal), TextStyle.Bold),
        };

        Scheme header = TuiTheme.HeaderScheme(scheme);

        TuiAttribute focus = header.GetAttributeForRole(VisualRole.Focus);
        Assert.Equal(Color.None, focus.Background);
        Assert.Equal(Color.White, focus.Foreground);
        Assert.Equal(TextStyle.Bold, focus.Style);
        Assert.Equal(scheme.Normal, header.Normal);
    }

    [Fact(DisplayName = "表头聚焦背景取 Normal 背景")]
    public void TheHeaderFocusUsesTheNormalBackground()
    {
        Scheme scheme = new()
        {
            Normal = new TuiAttribute(Color.White, new Color(StandardColor.DarkBlue)),
            Focus = new TuiAttribute(Color.Black, new Color(StandardColor.LightGray)),
        };

        Scheme header = TuiTheme.HeaderScheme(scheme);

        Assert.Equal(
            new Color(StandardColor.DarkBlue),
            header.GetAttributeForRole(VisualRole.Focus).Background);
    }
}
