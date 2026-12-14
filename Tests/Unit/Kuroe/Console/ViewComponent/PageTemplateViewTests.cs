using Kuroe.Console.PortContract;
using Kuroe.Console.Presentation;
using Kuroe.Console.ViewComponent;
using Xunit;

namespace Kuroe.Console.Tests.ViewComponent;

/// <summary>页面模板：路径、正文与底部提示三段；没有提示时页脚不占行，正文补满剩余高度。</summary>
public sealed class PageTemplateViewTests
{
    [Fact(DisplayName = "没有操作提示时页脚不占行，正文补满剩余高度")]
    public void AnEmptyHintListTakesNoRows()
    {
        PageTemplateView template = new() { Width = 40, Height = 10 };
        template.ShowPage(new PageViewModel.BlockPage([Text("一")]), resetScroll: true);
        template.ShowHints([]);

        template.Layout(new System.Drawing.Size(40, 10));

        Assert.False(template.HasHints);
        Assert.Equal(0, template.FooterRows);
        Assert.Equal(9, template.Body.Frame.Height);
    }

    [Fact(DisplayName = "有操作提示时页脚占一行，正文减少一行")]
    public void AHintListTakesOneRow()
    {
        PageTemplateView template = new() { Width = 40, Height = 10 };
        template.ShowPage(new PageViewModel.BlockPage([Text("一")]), resetScroll: true);
        template.ShowHints([new PageHint("F5", "刷新")]);

        template.Layout(new System.Drawing.Size(40, 10));

        Assert.True(template.HasHints);
        Assert.Equal(1, template.FooterRows);
        Assert.Equal(8, template.Body.Frame.Height);
    }

    [Fact(DisplayName = "通知显示时正文让出通知行数，隐藏后恢复")]
    public void NoticeRowsAreTakenFromTheBody()
    {
        PageTemplateView template = new() { Width = 40, Height = 10 };
        template.ShowPage(new PageViewModel.BlockPage([Text("一")]), resetScroll: true);
        template.ShowHints([new PageHint("F5", "刷新")]);

        template.ShowNoticeRows(3);
        template.Layout(new System.Drawing.Size(40, 10));

        Assert.Equal(5, template.Body.Frame.Height);

        template.ShowNoticeRows(0);
        template.Layout(new System.Drawing.Size(40, 10));

        Assert.Equal(8, template.Body.Frame.Height);
    }

    [Fact(DisplayName = "提示由有到无时页脚收起，正文恢复一行")]
    public void ClearingTheHintsRestoresTheBodyRow()
    {
        PageTemplateView template = new() { Width = 40, Height = 10 };
        template.ShowPage(new PageViewModel.BlockPage([Text("一")]), resetScroll: true);
        template.ShowHints([new PageHint("F5", "刷新")]);
        template.Layout(new System.Drawing.Size(40, 10));

        template.ShowHints([]);
        template.Layout(new System.Drawing.Size(40, 10));

        Assert.Equal(0, template.FooterRows);
        Assert.Equal(9, template.Body.Frame.Height);
    }

    private static PageSegment.Text Text(string text) => new([PageLine.Plain(text)]);
}